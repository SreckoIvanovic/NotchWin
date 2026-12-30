using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NotchWin.Services;

/// <summary>The picture Explorer shows for a file: a preview when there is one, otherwise the icon of its type.</summary>
internal static class ShellPicture
{
    /// <summary>Each picture takes a thread, and people drop a hundred files at once.</summary>
    private static readonly SemaphoreSlim Room = new(4);

    public static async Task<BitmapSource?> LoadAsync(string path, int pixels)
    {
        await Room.WaitAsync();
        try { return await StaTask.Run(() => Load(path, pixels)); }
        catch (Exception ex)
        {
            Log.Error("No picture for a file", ex);
            return null;
        }
        finally { Room.Release(); }
    }

    private static BitmapSource Load(string path, int pixels)
    {
        SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory);
        try
        {
            // While one thread waits for an icon, Windows tells the others that it isn't ready
            int result;
            IntPtr bitmap;
            for (int i = 0; (result = factory.GetImage(new SIZE { Width = pixels, Height = pixels }, 0, out bitmap)) == Pending && i < 60; i++)
                Thread.Sleep(50);
            Marshal.ThrowExceptionForHR(result);
            try { return ToImage(bitmap); }
            finally { DeleteObject(bitmap); }
        }
        finally { Marshal.ReleaseComObject(factory); }
    }

    /// <summary>WPF's own conversion drops the transparency, which leaves icons on a black square.</summary>
    private static BitmapSource ToImage(IntPtr bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<BITMAP>(), out var info) == 0) throw new InvalidOperationException("not a bitmap");
        int w = info.Width, h = Math.Abs(info.Height);
        var header = new BITMAPINFOHEADER
        {
            Size = Marshal.SizeOf<BITMAPINFOHEADER>(), Width = w, Height = -h /* top row first */, Planes = 1, BitCount = 32,
        };
        var pixels = new byte[w * h * 4];
        var screen = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(screen, bitmap, 0, h, pixels, ref header, 0) == 0) throw new InvalidOperationException("no pixels");
        }
        finally { ReleaseDC(IntPtr.Zero, screen); }

        bool transparent = false;
        for (int i = 3; i < pixels.Length && !transparent; i += 4) transparent = pixels[i] != 0;
        var image = BitmapSource.Create(w, h, 96, 96, transparent ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, pixels, w * 4);
        image.Freeze();
        return image;
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

    private const int Pending = unchecked((int)0x8000000A);

    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int Width, Height; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAP { public int Type, Width, Height, WidthBytes; public ushort Planes, BitsPixel; public IntPtr Bits; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, IntPtr context, in Guid iid, out IShellItemImageFactory item);
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(IntPtr h, int size, out BITMAP info);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, int start, int lines, byte[] bits, ref BITMAPINFOHEADER info, int usage);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
}
