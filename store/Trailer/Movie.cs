using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.MediaFoundation;
using NAudio.Wave;

namespace NotchWin.Trailer;

/// <summary>Writes an MP4 with the encoders that are part of Windows, in the format the Microsoft Store asks for.</summary>
internal sealed class Movie : IDisposable
{
    private const int AudioBlock = 4800; // samples, a tenth of a second

    private readonly string _path;
    private readonly IMFSinkWriter _writer;
    private readonly WaveFileReader _sound;
    private readonly int _width, _height, _fps, _video, _audio;
    private readonly long _soundLength;
    private long _frames, _samples;

    /// <param name="sound">16 bit stereo WAV file with 48 kHz.</param>
    /// <param name="megabits">Per second.</param>
    public Movie(string path, int width, int height, int fps, double megabits, string sound, TimeSpan length)
    {
        (_path, _width, _height, _fps) = (path, width, height, fps);
        _sound = new WaveFileReader(sound);
        _soundLength = (long)(length.TotalSeconds * _sound.WaveFormat.SampleRate);
        MediaFoundationApi.Startup();
        File.Delete(path);

        var options = MediaFoundationApi.CreateAttributes(2);
        options.SetUINT32(Mf.HardwareTransforms, 0); // the same picture on every PC
        MediaFoundationInterop.MFCreateSinkWriterFromURL(path, null, options, out _writer);

        var h264 = Picture(Mf.H264);
        h264.SetUINT32(Mf.Bitrate, (int)(megabits * 1_000_000));
        h264.SetUINT32(Mf.Profile, 100); // High
        h264.SetUINT32(Mf.Level, 42);
        _writer.AddStream(h264, out _video);
        var encoder = MediaFoundationApi.CreateAttributes(8);
        encoder.SetUINT32(Mf.RateControl, 1); // variable, with a limit
        encoder.SetUINT32(Mf.MeanBitrate, (int)(megabits * 1_000_000));
        encoder.SetUINT32(Mf.MaxBitrate, (int)(megabits * 1_200_000));
        encoder.SetUINT32(Mf.GroupSize, fps / 2);
        encoder.SetUINT32(Mf.BFrames, 2);
        encoder.SetUINT32(Mf.Cabac, 1);
        encoder.SetUINT32(Mf.QualityVsSpeed, 80);
        var raw = Picture(Mf.Nv12);
        raw.SetUINT32(Mf.Stride, width);
        _writer.SetInputMediaType(_video, raw, encoder);

        var aac = MediaFoundationApi.CreateMediaType();
        aac.SetGUID(Mf.MajorType, Mf.Audio);
        aac.SetGUID(Mf.SubType, Mf.Aac);
        aac.SetUINT32(Mf.SampleRate, _sound.WaveFormat.SampleRate);
        aac.SetUINT32(Mf.Channels, 2);
        aac.SetUINT32(Mf.BitsPerSample, 16);
        aac.SetUINT32(Mf.BytesPerSecond, 24000); // the most that this encoder can do
        _writer.AddStream(aac, out _audio);
        _writer.SetInputMediaType(_audio, MediaFoundationApi.CreateMediaTypeFromWaveFormat(_sound.WaveFormat), null);
        _writer.BeginWriting();
    }

    private IMFMediaType Picture(Guid format)
    {
        var t = MediaFoundationApi.CreateMediaType();
        t.SetGUID(Mf.MajorType, Mf.Video);
        t.SetGUID(Mf.SubType, format);
        t.SetUINT32(Mf.Interlace, 2); // progressive
        t.SetUINT64(Mf.FrameSize, (long)_width << 32 | (uint)_height);
        t.SetUINT64(Mf.FrameRate, (long)_fps << 32 | 1);
        t.SetUINT64(Mf.PixelAspect, 1L << 32 | 1);
        // Colors as on HD television
        t.SetUINT32(Mf.Primaries, 2);
        t.SetUINT32(Mf.Transfer, 5);
        t.SetUINT32(Mf.Matrix, 1);
        t.SetUINT32(Mf.Range, 2);
        return t;
    }

    /// <param name="nv12">See <see cref="Nv12"/>.</param>
    public void Add(byte[] nv12)
    {
        Write(_video, nv12, nv12.Length, Ticks(_frames, _fps), Ticks(_frames + 1, _fps));
        _frames++;
        // The sound keeps up with the picture
        while (_samples < _soundLength && Ticks(_samples, 48000) <= Ticks(_frames, _fps)) AddSound();
    }

    private void AddSound()
    {
        var format = _sound.WaveFormat;
        int count = (int)Math.Min(AudioBlock, _soundLength - _samples);
        var block = new byte[count * format.BlockAlign];
        _ = _sound.Read(block, 0, block.Length); // what is missing stays silent
        Write(_audio, block, block.Length, Ticks(_samples, format.SampleRate), Ticks(_samples + count, format.SampleRate));
        _samples += count;
    }

    private static long Ticks(long n, int perSecond) => n * TimeSpan.TicksPerSecond / perSecond;

    private void Write(int stream, byte[] data, int length, long from, long to)
    {
        var buffer = MediaFoundationApi.CreateMemoryBuffer(length);
        buffer.Lock(out var memory, out _, out _);
        Marshal.Copy(data, 0, memory, length);
        buffer.Unlock();
        buffer.SetCurrentLength(length);
        var sample = MediaFoundationApi.CreateSample();
        sample.AddBuffer(buffer);
        sample.SetSampleTime(from);
        sample.SetSampleDuration(to - from);
        _writer.WriteSample(stream, sample);
        Marshal.ReleaseComObject(sample);
        Marshal.ReleaseComObject(buffer);
    }

    public void Dispose()
    {
        while (_samples < _soundLength) AddSound();
        _writer.DoFinalize();
        Marshal.ReleaseComObject(_writer);
        _sound.Dispose();
        MoveIndexToTheStart(_path);
    }

    /// <summary>
    /// The encoder writes the index of an MP4 last. Up front, a browser can start to play before it has loaded all of it.
    /// </summary>
    private static void MoveIndexToTheStart(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        var parts = Boxes(file, 0, file.Length).ToList();
        var index = parts.Single(b => b.Name == "moov");
        var data = parts.Single(b => b.Name == "mdat");
        if (index.Start < data.Start) return;

        // The index lists where every piece of picture and sound is, and all of them move back by its own length
        void Shift(int start, int end)
        {
            foreach (var (name, from, to) in Boxes(file, start, end))
            {
                if (name is "trak" or "mdia" or "minf" or "stbl") Shift(from + 8, to);
                if (name != "stco") continue;
                int count = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(from + 12));
                for (int i = 0; i < count; i++)
                {
                    var place = file.AsSpan(from + 16 + i * 4);
                    BinaryPrimitives.WriteUInt32BigEndian(place, BinaryPrimitives.ReadUInt32BigEndian(place) + (uint)(index.End - index.Start));
                }
            }
        }
        Shift(index.Start + 8, index.End);

        using var result = File.Create(path);
        foreach (var (_, start, end) in parts.Where(b => b != index && b.Start < data.Start).Append(index).Concat(parts.Where(b => b != index && b.Start >= data.Start)))
            result.Write(file, start, end - start);
    }

    private static IEnumerable<(string Name, int Start, int End)> Boxes(byte[] file, int start, int end)
    {
        for (int at = start; at < end - 8;)
        {
            long length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at));
            if (length == 1) length = BinaryPrimitives.ReadInt64BigEndian(file.AsSpan(at + 8)); // too long for four bytes
            if (length < 8) yield break;
            yield return (System.Text.Encoding.ASCII.GetString(file, at + 4, 4), at, at + (int)length);
            at += (int)length;
        }
    }

    /// <summary>
    /// Turns a picture into what video encoders take: the brightness of every pixel, and the color of every four together.
    /// </summary>
    public static unsafe void Nv12(byte[] bgra, int width, int height, byte[] nv12)
    {
        fixed (byte* source = bgra, target = nv12)
        {
            for (int y = 0; y < height; y++)
            {
                byte* p = source + y * width * 4, luma = target + y * width;
                for (int x = 0; x < width; x++, p += 4) luma[x] = (byte)(16.5 + 0.182586 * p[2] + 0.614231 * p[1] + 0.062007 * p[0]);
            }
            for (int y = 0; y < height; y += 2)
            {
                byte* top = source + y * width * 4, bottom = top + width * 4, chroma = target + width * height + y / 2 * width;
                for (int x = 0; x < width; x += 2)
                {
                    // The color belongs to the left one of two pixels, so its neighbors on both sides count half as much
                    int a = x == 0 ? 0 : (x - 1) * 4, b = x * 4, c = (x + 1) * 4;
                    double blue = Weigh(0), green = Weigh(1), red = Weigh(2);
                    chroma[x] = (byte)(128.5 - 0.100644 * red - 0.338572 * green + 0.439216 * blue);
                    chroma[x + 1] = (byte)(128.5 + 0.439216 * red - 0.398942 * green - 0.040274 * blue);
                    double Weigh(int i) => (top[a + i] + bottom[a + i] + 2 * (top[b + i] + bottom[b + i]) + top[c + i] + bottom[c + i]) / 8.0;
                }
            }
        }
    }

    /// <summary>A smaller version of a picture: every three by three pixels become two by two.</summary>
    public static byte[] TwoThirds(byte[] nv12, int width, int height)
    {
        var small = new byte[nv12.Length * 4 / 9];
        Shrink(0, width, height, 1, 0);
        Shrink(width * height, width / 2, height / 2, 2, small.Length * 2 / 3);
        return small;

        void Shrink(int from, int columns, int rows, int channels, int to) => Parallel.For(0, rows / 3 * 2, row =>
        {
            // Each of the two has one pixel for itself and half of the one in the middle, in both directions
            int middle = from + (row / 2 * 3 + 1) * columns * channels, own = middle + (row % 2 == 0 ? -1 : 1) * columns * channels;
            int target = to + row * columns * channels * 2 / 3;
            for (int x = 0; x < columns * channels; x += 3 * channels)
                for (int c = x; c < x + channels; c++, target++)
                {
                    int left = 2 * nv12[own + c] + nv12[middle + c];
                    int center = 2 * nv12[own + c + channels] + nv12[middle + c + channels];
                    int right = 2 * nv12[own + c + 2 * channels] + nv12[middle + c + 2 * channels];
                    small[target] = (byte)((2 * left + center + 4) / 9);
                    small[target + channels] = (byte)((2 * right + center + 4) / 9);
                    if (c == x + channels - 1) target += channels;
                }
        });
    }

    /// <summary>Saves pictures out of a finished movie, to see what is really in it.</summary>
    public static void Peek(string path, string folder, IEnumerable<double> seconds)
    {
        MediaFoundationApi.Startup();
        var options = MediaFoundationApi.CreateAttributes(1);
        options.SetUINT32(Mf.VideoProcessing, 1);
        MediaFoundationInterop.MFCreateSourceReaderFromURL(path, options, out var reader);
        const int video = unchecked((int)0xFFFFFFFC);
        var rgb = MediaFoundationApi.CreateMediaType();
        rgb.SetGUID(Mf.MajorType, Mf.Video);
        rgb.SetGUID(Mf.SubType, Mf.Rgb32);
        reader.SetCurrentMediaType(video, IntPtr.Zero, rgb);
        reader.GetCurrentMediaType(video, out var type);
        type.GetUINT64(Mf.FrameSize, out long size);
        type.GetUINT64(Mf.FrameRate, out long rate);
        int width = (int)(size >> 32), height = (int)size;
        Console.WriteLine($"{width} x {height}, {(rate >> 32) / (double)(int)rate:0.##} frames per second");

        long last = 0, count = 0;
        var wanted = new Queue<double>(seconds.Order());
        while (true)
        {
            reader.ReadSample(video, 0, out _, out var flags, out ulong time, out var sample);
            if ((flags & MF_SOURCE_READER_FLAG.MF_SOURCE_READERF_ENDOFSTREAM) != 0) break;
            if (sample == null) continue;
            (last, count) = ((long)time, count + 1);
            if (wanted.TryPeek(out double next) && time >= next * TimeSpan.TicksPerSecond - 1000)
            {
                wanted.Dequeue();
                sample.ConvertToContiguousBuffer(out var buffer);
                buffer.Lock(out var memory, out _, out int length);
                var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, memory, length, width * 4);
                Stills.Save(image, Path.Combine(folder, $"{next:00.00}.png"));
                buffer.Unlock();
                Marshal.ReleaseComObject(buffer);
            }
            Marshal.ReleaseComObject(sample);
        }
        Console.WriteLine($"{count} frames, the last one at {last / (double)TimeSpan.TicksPerSecond:0.000} s");
    }

    private static class Mf
    {
        public static readonly Guid
            MajorType = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SubType = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Video = new("73646976-0000-0010-8000-00aa00389b71"), Audio = new("73647561-0000-0010-8000-00aa00389b71"),
            H264 = new("34363248-0000-0010-8000-00aa00389b71"), Nv12 = new("3231564e-0000-0010-8000-00aa00389b71"),
            Rgb32 = new("00000016-0000-0010-8000-00aa00389b71"), Aac = new("00001610-0000-0010-8000-00aa00389b71"),
            Interlace = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), FrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d"),
            FrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), PixelAspect = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),
            Primaries = new("dbfbe4d7-0740-4ee0-8192-850ab0e21935"), Transfer = new("5fb0fce9-be5c-4935-a811-ec838f8eed93"),
            Matrix = new("3e23d450-2c75-4d25-a00e-b91670d12327"), Range = new("c21b8ee5-b956-4071-8daf-325edf5cab11"),
            Bitrate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Profile = new("ad76a80b-2d5c-4e0b-b375-64e520137036"),
            Level = new("96f66574-11c5-4015-8666-bff516436da7"), Stride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            SampleRate = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), Channels = new("37e48bf5-645e-4c5b-89de-ada9e29b696a"),
            BitsPerSample = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), BytesPerSecond = new("1aab75c8-cfef-451c-ab95-ac034b8e1731"),
            HardwareTransforms = new("a634a91c-822b-41b9-a494-4de4643612b0"),
            VideoProcessing = new("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"),
            RateControl = new("1c0608e9-370c-4710-8a58-cb6181c42423"), MeanBitrate = new("f7222374-2144-4815-b550-a37f8e12ee52"),
            MaxBitrate = new("9651eae4-39b9-4ebf-85ef-d7f444ec7465"), GroupSize = new("95f31b26-95a4-41aa-9303-246a7fc6eef1"),
            BFrames = new("8d390aac-dc5c-4200-b57f-814d04babab2"), Cabac = new("ee6cad62-d305-4248-a50e-e1b255f7caf8"),
            QualityVsSpeed = new("98332df8-03cd-476b-89fa-3f9e442dec9f");
    }
}
