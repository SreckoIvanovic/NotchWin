using System.IO;
using NAudio.Wave;

namespace NotchWin.Trailer;

/// <summary>One sound: called once for every sample, in order, with the seconds since it began.</summary>
internal delegate double Voice(double t);

/// <summary>
/// The music and the sounds of the trailer, worked out from what happens in it. Play starts the music, "next track" changes
/// the song, the volume slider turns it down and a dimmer display makes it duller. Every instrument is a few lines of
/// arithmetic, so there is nothing in it that belongs to somebody else.
/// </summary>
internal sealed class Soundtrack
{
    public const int Rate = 48000;
    private const double Beat = Story.Beat, Bar = Story.Bar, Step = Beat / 4; // a sixteenth
    private const double Loudest = 0.84; // -1.5 dB, so that nothing clips after the encoder

    private static readonly int Samples = (int)Math.Round(Story.Length * Rate);

    /// <summary>Far too quiet to hear. In perfect silence filters end up with numbers so small that the processor gets slow.</summary>
    internal static double Hiss(int i) => i % 2 == 0 ? 1e-15 : -1e-15;

    private readonly ILookup<string, double> _cues;
    private readonly IReadOnlyList<double> _volume, _brightness;
    private readonly Random _random = new(5);

    /// <param name="cues">What happens, and when.</param>
    /// <param name="volume">The slider in the notch, for every picture of the film.</param>
    /// <param name="brightness">The other slider.</param>
    public Soundtrack(IEnumerable<(double Time, string Name)> cues, IReadOnlyList<double> volume, IReadOnlyList<double> brightness)
    {
        _cues = cues.ToLookup(c => c.Name, c => c.Time);
        (_volume, _brightness) = (volume, brightness);
    }

    /// <returns>What it consists of, and how loud each part is.</returns>
    public IReadOnlyList<string> Write(string path)
    {
        var notes = new List<string>();
        double[] songs = _cues["song"].ToArray();
        double fullscreen = _cues["fullscreen"].Single(), end = _cues["end"].Single();

        var music = new Stereo(Samples);
        var players = new (Action<Mixer> Play, double From, double To)[]
        {
            (m => MidnightDrive(m, songs[0]), songs[0], songs[1]),
            (m => PaperLanterns(m, songs[1]), songs[1], songs[2]),
            (m => SlowTides(m, songs[2], fullscreen, end), songs[2], end),
        };
        foreach (var (play, from, to) in players)
        {
            var mixer = new Mixer(room: 1.5);
            play(mixer);
            // A player cuts a song off when the next one starts, echoes and all
            music.Add(mixer.Finish(), t => Math.Clamp((t - from) / 0.004, 0, 1) * Math.Clamp((to + 0.012 - t) / 0.012, 0, 1));
            notes.AddRange(mixer.Notes);
        }
        FollowTheSliders(music);

        var film = new Mixer(room: 2.8);
        Score(film, songs[0], end);
        Effects(film, fullscreen, end);
        notes.AddRange(film.Notes);

        var all = film.Finish();
        all.Add(music, _ => 1);
        double loudness = Loudness.Of(all);
        all.Scale(Math.Pow(10, (-16 - loudness) / 20));
        Limit(all);
        notes.Add($"all of it {Loudness.Of(all):0.0} LUFS, highest peak {20 * Math.Log10(Math.Max(all.Left.Max(Math.Abs), all.Right.Max(Math.Abs))):0.0} dB");
        Save(all, path);
        return notes;
    }

    // ---- The songs ----

    private const int Kick = 0, Snap = 1, Hat = 2, OpenHat = 3;

    /// <summary>One bar of neon: an octave bass, a fast arpeggio and a snare that stops dead.</summary>
    private void MidnightDrive(Mixer m, double at)
    {
        m.Part("drive bass", -20, room: 0.03, play: p =>
        {
            int[] line = { 35, 47, 35, 47, 31, 43, 33, 45 };
            for (int i = 0; i < line.Length; i++) p.Play(at + i * 2 * Step, 0.27, SawBass(line[i]), i % 2 == 0 ? 1 : 0.7);
        });
        m.Part("drive arpeggio", -24, room: 0.25, echo: 0.3, play: p =>
        {
            int[] line = { 71, 74, 78, 83, 78, 74, 71, 74, 71, 74, 79, 83, 73, 76, 81, 85 };
            for (int i = 0; i < line.Length; i++) p.Play(at + i * Step, 0.4, Pluck(line[i]), i % 4 == 0 ? 1 : 0.75, i % 2 == 0 ? -0.35 : 0.35);
        });
        m.Part("drive chords", -25, room: 0.3, play: p =>
        {
            Chord(p, at, 7.6 * Step, new[] { 59, 62, 66 }, 2400);
            Chord(p, at + 8 * Step, 3.6 * Step, new[] { 55, 59, 62, 67 }, 2600);
            Chord(p, at + 12 * Step, 3.9 * Step, new[] { 57, 61, 64, 69 }, 2900);
        });
        m.Part("drive kick", -21, play: p => { for (int i = 0; i < 4; i++) p.Play(at + i * Beat, 0.4, KickDrum()); });
        m.Part("drive snare", -23, room: 0.35, play: p => { foreach (int i in new[] { 4, 12 }) p.Play(at + i * Step, 0.22, GatedSnare()); });
        m.Part("drive hats", -33, play: p => { for (int i = 0; i < 16; i++) p.Play(at + i * Step, 0.2, HiHat(i % 4 == 2 ? 16 : 60), i % 4 == 2 ? 1 : 0.4, 0.2); });
    }

    /// <summary>One bar of wood: a marimba over a soft bass.</summary>
    private void PaperLanterns(Mixer m, double at)
    {
        m.Part("lanterns melody", -19, room: 0.3, echo: 0.22, play: p =>
        {
            foreach (var (step, note) in new[] { (0, 74), (2, 76), (3, 78), (6, 81), (8, 83), (10, 81), (12, 78), (14, 76) })
                p.Play(at + step * Step, 1.1, Marimba(note), step % 8 == 0 ? 1 : 0.8, 0.15);
        });
        m.Part("lanterns hands", -23, room: 0.3, play: p =>
        {
            foreach (var (step, note) in new[] { (0, 55), (3, 62), (5, 59), (6, 66), (8, 57), (11, 64), (13, 61), (14, 69) })
                p.Play(at + step * Step, 1.1, Marimba(note), 0.8, -0.3);
        });
        m.Part("lanterns bass", -22, play: p =>
        {
            p.Play(at, 7.5 * Step, RoundBass(43));
            p.Play(at + 8 * Step, 7.5 * Step, RoundBass(45));
        });
        m.Part("lanterns pad", -28, room: 0.5, play: p =>
        {
            Pad(p, at, 8 * Step, new[] { 59, 62, 66 }, 0.12, 1300);
            Pad(p, at + 8 * Step, 8 * Step, new[] { 57, 61, 64 }, 0.12, 1300);
        });
        m.Part("lanterns shaker", -35, room: 0.1, play: p => { for (int i = 0; i < 16; i++) p.Play(at + i * Step, 0.12, Shaker(), i % 4 == 2 ? 1 : 0.45, 0.3); });
        m.Part("lanterns wood", -29, room: 0.3, play: p => { foreach (int i in new[] { 4, 12, 15 }) p.Play(at + i * Step, 0.15, Wood(), i == 15 ? 0.5 : 1, -0.2); });
    }

    // The notes of the pad change as little as possible from chord to chord; the bass says where we are
    private static readonly (int Bass, int[] Pad, int[] Keys)[] Tides =
    {
        (38, new[] { 57, 59, 64, 66 }, new[] { 69, 74, 76, 78, 76, 74 }), // D
        (42, new[] { 57, 61, 64, 66 }, new[] { 73, 76, 78, 81, 78, 76 }), // F# minor
        (35, new[] { 57, 62, 64, 66 }, new[] { 74, 78, 81, 83, 81, 78 }), // B minor
        (43, new[] { 57, 59, 62, 66 }, new[] { 71, 74, 78, 81, 78, 76 }), // G
    };
    private static readonly (int Bass, int[] Pad, int[] Keys) BeforeTheEnd = (45, new[] { 55, 59, 62, 64 }, new[] { 69, 74, 76, 79, 81, 83 }); // A, which wants to go home to D
    private static readonly int[] KeySteps = { 0, 3, 6, 8, 11, 14 };

    /// <summary>The song that stays: an electric piano that rises and falls like water, over a slow beat.</summary>
    private void SlowTides(Mixer m, double at, double fullscreen, double end)
    {
        int bars = (int)Math.Round((end - at) / Bar);
        var chords = Enumerable.Range(0, bars).Select(b => b == bars - 1 ? BeforeTheEnd : Tides[b % 4]).ToArray();
        double Start(int bar) => at + bar * Bar;

        // The beat makes room for the film as well
        var kicks = Enumerable.Range(0, bars).SelectMany(b => new[] { 0, 6, 8 }.Concat(b % 2 == 1 ? new[] { 15 } : Array.Empty<int>()).Select(s => Start(b) + s * Step)).Where(t => t < fullscreen - 0.01).ToArray();
        double Duck(double t)
        {
            int i = Array.BinarySearch(kicks, t);
            i = i >= 0 ? i : ~i - 1;
            return i < 0 ? 1 : 1 - 0.55 * Math.Exp(-(t - kicks[i]) * 7) * Math.Clamp((t - kicks[i]) / 0.006, 0, 1);
        }

        double Loose() => _random.NextDouble() * 0.009; // nobody plays exactly on time
        m.Part("tides right hand", -20.5, room: 0.28, echo: 0.24, play: p =>
        {
            for (int b = 0; b < bars; b++)
                for (int i = 0; i < KeySteps.Length; i++)
                    p.Play(Start(b) + KeySteps[i] * Step + Loose(), 1.9, Keys(chords[b].Keys[i], i is 0 or 3 ? 1 : 0.72), i is 0 or 3 ? 1 : 0.8, i % 2 == 0 ? 0 : 0.3);
        });
        m.Part("tides left hand", -24, room: 0.25, play: p =>
        {
            for (int b = 0; b < bars; b++)
                foreach (var (step, length, strength) in new[] { (0, 1.7, 0.8), (10, 0.9, 0.55) })
                    foreach (int note in chords[b].Pad) p.Play(Start(b) + step * Step + Loose(), length, Keys(note, strength), strength, -0.35, fade: 0.12);
        });
        m.Part("tides sparkle", -31, room: 0.6, echo: 0.5, play: p =>
        {
            for (int b = 4; b < bars; b++)
                foreach (var (step, i) in new[] { (5, 3), (10, 4), (13, 2) })
                    p.Play(Start(b) + step * Step, 1.6, Bell(chords[b].Keys[i] + 12), 0.8, step == 10 ? 0.5 : -0.5);
        });
        m.Part("tides pad", -23.5, room: 0.4, shape: Duck, play: p =>
        {
            for (int b = 0; b < bars; b++) Pad(p, Start(b), Bar, chords[b].Pad, b == 0 ? 0.05 : 0.3, 1500);
        });
        m.Part("tides bass", -21, shape: t => 0.35 + 0.65 * Duck(t), play: p =>
        {
            for (int b = 0; b < bars; b++)
            {
                int note = chords[b].Bass;
                p.Play(Start(b), 5.6 * Step, RoundBass(note));
                p.Play(Start(b) + 6 * Step, 1.7 * Step, RoundBass(note), 0.8);
                p.Play(Start(b) + 8 * Step, 4.6 * Step, RoundBass(note));
                p.Play(Start(b) + 14 * Step, 1.7 * Step, RoundBass(note + 7), 0.7);
            }
        });
        m.Part("tides kick", -21, play: p => { foreach (double t in kicks) p.Play(t, 0.45, KickDrum()); });
        void Rhythm(string name, double loudness, double room, int fromBar, double length, Func<int, double> strength, Func<int, Voice> drum, double pan) => m.Part(name, loudness, room: room, play: p =>
        {
            for (int b = fromBar; b < bars; b++)
                for (int s = 0; s < 16; s++)
                    if (strength(s) > 0 && Start(b) + s * Step < fullscreen - 0.01) p.Play(Start(b) + s * Step, length, drum(s), strength(s), pan);
        });
        Rhythm("tides snap", -26, 0.4, 1, 0.3, s => s is 4 or 12 ? 1 : 0, _ => FingerSnap(), 0);
        Rhythm("tides hats", -33.5, 0.05, 0, 0.25, s => s % 4 == 2 ? 1 : s % 2 == 0 ? 0.5 : s is 7 or 15 ? 0.3 : 0, s => HiHat(s % 4 == 2 ? 24 : 70), 0.25);
        Rhythm("tides shaker", -37, 0.1, 4, 0.12, s => s % 4 == 2 ? 1 : 0.5, _ => Shaker(), -0.35);
        m.Part("tides runs", -32, room: 0.35, echo: 0.35, play: p =>
        {
            for (int b = 8; b < bars; b++)
                for (int s = 0; s < 16; s++)
                    p.Play(Start(b) + s * Step, 0.4, Pluck(chords[b].Keys[s * 5 % 6]), s % 4 == 0 ? 1 : 0.7, 0.5 * Math.Sin(s * 1.3));
        });
    }

    /// <summary>What belongs to the film and not to the player: a quiet start, and the chord at the end.</summary>
    private void Score(Mixer m, double music, double end)
    {
        double land = _cues["land"].Single();
        m.Part("opening pad", -31, room: 0.6, play: p => Pad(p, 0, music - 0.25, new[] { 50, 57, 64, 69 }, 2.2, 900));
        m.Part("opening keys", -27, room: 0.6, echo: 0.4, play: p =>
        {
            foreach (int note in new[] { 50, 57 }) p.Play(0.12, 2.6, Keys(note, 0.5), 1.3);
            foreach (var (beat, note) in new[] { (1, 69), (2, 74), (3, 76), (4, 78), (6, 81) }) p.Play(land + beat * Beat, 2.4, Keys(note, 0.5), 1, beat % 2 == 0 ? 0.3 : -0.3);
        });
        m.Part("last chord", -17, room: 0.5, play: p =>
        {
            foreach (var (i, note) in new[] { 50, 57, 62, 66, 69, 76, 81 }.Select((n, i) => (i, n))) p.Play(end + i * 0.028, 4.4, Keys(note, 0.8), i < 5 ? 1 : 0.7, (i % 3 - 1) * 0.35);
        });
        m.Part("last pad", -24, room: 0.5, play: p => Pad(p, end, 2.6, new[] { 57, 62, 64, 66, 69 }, 0.05, 2200, release: 2));
        m.Part("last bass", -23, play: p => p.Play(end, 4, RoundBass(38), fade: 3.4));
    }

    private void Effects(Mixer m, double fullscreen, double end)
    {
        void Each(string cue, double loudness, double length, Func<Voice> voice, double room = 0.15) => m.Part(cue, loudness, room: room, play: p => { foreach (double t in _cues[cue]) p.Play(t, length, voice()); });
        double land = _cues["land"].Single();
        m.Part("swells", -29, room: 0.4, play: p =>
        {
            p.Play(land - 1.5, 1.52, Swell(1.5, 500, 5000));
            p.Play(end - 1.9, 1.92, Swell(1.9, 400, 7000));
        });
        m.Part("booms", -22, room: 0.3, play: p => { foreach (double t in new[] { land, end }) p.Play(t, 1.8, Boom()); });
        Each("open", -35, 0.3, () => Whoop(170, 330));
        Each("close", -36, 0.3, () => Whoop(310, 160));
        Each("click", -36, 0.06, Tick);
        Each("pick", -37, 0.08, Tick);
        Each("drop", -31, 0.25, Thud);
        Each("swipe", -37, 0.35, () => Swell(0.12, 1200, 3500));
        Each("message", -35, 0.24, () => Whoop(230, 400));
        // Each color is a step higher than the one before
        m.Part("themes", -26, room: 0.4, play: p => { foreach (var (t, note) in _cues["theme"].Zip(new[] { 74, 78, 81, 86 })) p.Play(t, 1.3, Bell(note), 0.8); });
        m.Part("banner", -23, room: 0.4, play: p =>
        {
            foreach (double t in _cues["banner"])
            {
                p.Play(t, 1.4, Bell(81), 0.8, -0.1);
                p.Play(t + 0.11, 1.6, Bell(86), 1, 0.1);
            }
        });
        // The beach in the film: the sea runs up the sand in the picture as it does here
        m.Part("sea", -27, play: p => { foreach (double side in new[] { -1.0, 1.0 }) p.Play(fullscreen, end - 0.95 - fullscreen, Sea(fullscreen, end - 0.95 - fullscreen, side), 1, side * 0.8); });
    }

    /// <summary>The volume slider turns the music down, and a dark display makes it dull.</summary>
    private void FollowTheSliders(Stereo music)
    {
        var filters = new[] { new Filter(), new Filter() };
        double At(IReadOnlyList<double> values, int sample)
        {
            double at = Math.Min((double)sample / Rate * Scene.Fps, values.Count - 1.001);
            return values[(int)at] + (values[(int)at + 1] - values[(int)at]) * (at - (int)at);
        }
        for (int i = 0; i < Samples; i++)
        {
            double gain = Math.Pow(At(_volume, i) / _volume[0], 1.25), bright = At(_brightness, i) / _brightness[0];
            double cutoff = 20000 * bright * bright;
            music.Left[i] = (float)(gain * (bright < 0.999 ? filters[0].Low(music.Left[i], cutoff) : filters[0].Follow(music.Left[i], cutoff)));
            music.Right[i] = (float)(gain * (bright < 0.999 ? filters[1].Low(music.Right[i], cutoff) : filters[1].Follow(music.Right[i], cutoff)));
        }
    }

    // ---- The instruments ----

    private static double Hz(double note) => 440 * Math.Pow(2, (note - 69) / 12);
    private double Noise() => _random.NextDouble() * 2 - 1;

    /// <summary>A saw wave with its corners rounded off, or it would ring.</summary>
    private static Func<double> Saw(double hz, double phase)
    {
        double step = hz / Rate;
        return () =>
        {
            phase += step;
            if (phase >= 1) phase -= 1;
            double v = 2 * phase - 1;
            if (phase < step) { double t = phase / step; v -= t + t - t * t - 1; }
            else if (phase > 1 - step) { double t = (phase - 1) / step; v -= t * t + t + t + 1; }
            return v;
        };
    }

    private static Voice Keys(int note, double strength)
    {
        double w = 2 * Math.PI * Hz(note), fade = 1.5 + Hz(note) / 600;
        return t => Math.Min(1, t / 0.003) * Math.Exp(-t * fade)
            * Math.Sin(w * t + strength * (1.3 * Math.Exp(-t * 8) + 0.2) * Math.Sin(w * t) + 0.3 * strength * Math.Exp(-t * 28) * Math.Sin(14 * w * t));
    }

    private static Voice Bell(int note)
    {
        double w = 2 * Math.PI * Hz(note);
        return t => Math.Min(1, t / 0.002) * (Math.Sin(w * t) * Math.Exp(-t * 4) + 0.28 * Math.Sin(2.76 * w * t) * Math.Exp(-t * 11) + 0.1 * Math.Sin(5.4 * w * t) * Math.Exp(-t * 26));
    }

    private static Voice Marimba(int note)
    {
        double w = 2 * Math.PI * Hz(note);
        return t => Math.Min(1, t / 0.002) * (Math.Sin(w * t) * Math.Exp(-t * 5.5) + 0.3 * Math.Sin(3.93 * w * t) * Math.Exp(-t * 20) + 0.1 * Math.Sin(9.2 * w * t) * Math.Exp(-t * 55));
    }

    private static Voice RoundBass(int note)
    {
        double w = 2 * Math.PI * Hz(note);
        return t => Math.Min(1, t / 0.008) * (0.72 + 0.28 * Math.Exp(-t * 6)) * Math.Tanh(1.5 * (Math.Sin(w * t) + 0.3 * Math.Sin(2 * w * t) + 0.1 * Math.Sin(3 * w * t)));
    }

    private Voice SawBass(int note)
    {
        var (a, b, filter) = (Saw(Hz(note), 0), Saw(Hz(note) * 1.004, 0.3), new Filter(1.1));
        return t => Math.Min(1, t / 0.004) * filter.Low(a() + 0.7 * b(), 180 + 1500 * Math.Exp(-t * 14));
    }

    private Voice Pluck(int note)
    {
        var (a, b, filter) = (Saw(Hz(note), 0), Saw(Hz(note) * 1.006, 0.5), new Filter(1.2));
        return t => Math.Min(1, t / 0.002) * Math.Exp(-t * 8) * filter.Low(a() + 0.6 * b(), 500 + 4600 * Math.Exp(-t * 18));
    }

    private void Chord(Part p, double at, double length, int[] notes, double cutoff)
    {
        foreach (int note in notes)
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var (a, b, filter) = (Saw(Hz(note + 0.06 * side), _random.NextDouble()), Saw(Hz(note - 0.09 * side), _random.NextDouble()), new Filter());
                p.Play(at, length, t => Math.Min(1, t / 0.012) * filter.Low(a() + b(), cutoff * (0.55 + 0.45 * Math.Exp(-t * 5))), 1, side * 0.7);
            }
    }

    private void Pad(Part p, double at, double length, int[] notes, double attack, double cutoff, double release = 0.55)
    {
        foreach (int note in notes)
            foreach (double side in new[] { -1.0, 1.0 })
            {
                var (a, b, c, filter) = (Saw(Hz(note), _random.NextDouble()), Saw(Hz(note + 0.07 * side), _random.NextDouble()), Saw(Hz(note - 0.1 * side), _random.NextDouble()), new Filter());
                double shift = _random.NextDouble() * 6;
                p.Play(at, length + release, t => Smooth(t / attack) * Smooth((length + release - t) / release) * filter.Low(a() + b() + c(), cutoff * (0.8 + 0.2 * Math.Sin(t * 1.1 + shift))), 1, side * 0.85, fade: 0);
            }
    }

    private Voice KickDrum() => t => Math.Exp(-t * 8) * Math.Sin(2 * Math.PI * (47 * t + 105 / 30.0 * (1 - Math.Exp(-30 * t)))) + 0.12 * Noise() * Math.Exp(-t * 420);

    private Voice FingerSnap()
    {
        var filter = new Filter(2.2);
        return t => filter.Band(Noise(), 1900) * (0.6 * Math.Exp(-t * 300) + (t > 0.011 ? 0.6 * Math.Exp(-(t - 0.011) * 300) : 0) + (t > 0.022 ? Math.Exp(-(t - 0.022) * 32) : 0));
    }

    private Voice GatedSnare()
    {
        var filter = new Filter(0.8);
        return t => (0.9 * Math.Sin(2 * Math.PI * (185 * t + 3 * (1 - Math.Exp(-40 * t)))) * Math.Exp(-t * 22) + filter.Band(Noise(), 2600) * (0.5 + 0.5 * Math.Exp(-t * 18))) * Smooth((0.17 - t) / 0.02);
    }

    private Voice HiHat(double decay)
    {
        var filter = new Filter();
        return t => Math.Min(1, t / 0.001) * filter.High(Noise(), 8500) * Math.Exp(-t * decay);
    }

    private Voice Shaker()
    {
        var filter = new Filter(1.4);
        return t => filter.Band(Noise(), 6200) * Smooth(t / 0.025) * Math.Exp(-t * 34);
    }

    private static Voice Wood() => t => Math.Min(1, t / 0.001) * (Math.Sin(2 * Math.PI * 830 * t) * Math.Exp(-t * 60) + 0.5 * Math.Sin(2 * Math.PI * 1370 * t) * Math.Exp(-t * 90));

    private static Voice Boom() => t => Math.Min(1, t / 0.006) * Math.Exp(-t * 2.6) * Math.Sin(2 * Math.PI * (36.7 * t + 60 / 9.0 * (1 - Math.Exp(-9 * t))));

    private Voice Whoop(double from, double to)
    {
        double phase = 0;
        var filter = new Filter();
        return t =>
        {
            phase += (from + (to - from) * Smooth(t / 0.13)) / Rate;
            return Smooth(t / 0.03) * Math.Exp(-t * 15) * (Math.Sin(2 * Math.PI * phase) + 0.5 * filter.Low(Noise(), 900));
        };
    }

    private Voice Tick() => t => Math.Exp(-t * 330) * (Math.Sin(2 * Math.PI * 2300 * t) + 0.5 * Noise());

    private Voice Thud()
    {
        var filter = new Filter();
        return t => Math.Min(1, t / 0.002) * (Math.Exp(-t * 24) * Math.Sin(2 * Math.PI * (118 * t + 1.6 * (1 - Math.Exp(-50 * t)))) + 0.5 * filter.Low(Noise(), 1500) * Math.Exp(-t * 90));
    }

    /// <summary>Air that rises to its peak after the given seconds.</summary>
    private Voice Swell(double peak, double from, double to)
    {
        var filter = new Filter(1.5);
        return t => filter.Band(Noise(), from * Math.Pow(to / from, Math.Min(1, t / peak))) * (t < peak ? Math.Pow(t / peak, 2.4) : Math.Exp(-(t - peak) * 40));
    }

    private Voice Sea(double at, double length, double side)
    {
        var (deep, bright) = (new Filter(0.6), new Filter(0.6));
        return t =>
        {
            double run = 0.5 + 0.5 * Math.Sin((at + t) * 1.15 + side * 0.2), noise = Noise();
            return Smooth(t / 0.5) * Smooth((length - t) / 0.45) * (0.9 * deep.Low(noise, 420) + (0.12 + 0.5 * run * run) * bright.Band(noise, 1500 + 1500 * run));
        };
    }

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // ---- The mixing desk ----

    internal sealed class Stereo(int samples)
    {
        public readonly float[] Left = new float[samples], Right = new float[samples];

        public void Add(Stereo other, Func<double, double> level)
        {
            for (int i = 0; i < Left.Length; i++)
            {
                double v = level((double)i / Rate);
                Left[i] += (float)(other.Left[i] * v);
                Right[i] += (float)(other.Right[i] * v);
            }
        }

        public void Scale(double by)
        {
            for (int i = 0; i < Left.Length; i++) (Left[i], Right[i]) = ((float)(Left[i] * by), (float)(Right[i] * by));
        }
    }

    private sealed class Part(Stereo to)
    {
        /// <param name="pan">-1 is left, 1 is right.</param>
        /// <param name="fade">The last moments fade away, or the end would click.</param>
        public void Play(double at, double length, Voice voice, double level = 1, double pan = 0, double fade = 0.02)
        {
            int first = (int)Math.Round(at * Rate), count = (int)(length * Rate);
            double left = level * Math.Cos((pan + 1) * Math.PI / 4), right = level * Math.Sin((pan + 1) * Math.PI / 4);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Rate, v = voice(t) * (fade > 0 ? Smooth((length - t) / fade) : 1);
                if (first + i < 0 || first + i >= Samples) continue;
                to.Left[first + i] += (float)(v * left);
                to.Right[first + i] += (float)(v * right);
            }
        }
    }

    /// <summary>Puts the parts together, each as loud as it should sound, in a room with an echo.</summary>
    private sealed class Mixer(double room)
    {
        private readonly Stereo _out = new(Samples);
        private readonly float[] _room = new float[Samples], _echo = new float[Samples];

        public List<string> Notes { get; } = new();

        /// <param name="loudness">In LUFS. Setting this instead of a level keeps the balance when an instrument changes.</param>
        public void Part(string name, double loudness, Action<Part> play, double room = 0, double echo = 0, Func<double, double>? shape = null)
        {
            var part = new Stereo(Samples);
            play(new Part(part));
            if (shape != null)
                for (int i = 0; i < Samples; i++)
                {
                    double v = shape((double)i / Rate);
                    (part.Left[i], part.Right[i]) = ((float)(part.Left[i] * v), (float)(part.Right[i] * v));
                }
            double gain = Math.Pow(10, (loudness - Loudness.Of(part)) / 20);
            float peak = 0;
            for (int i = 0; i < Samples; i++)
            {
                double l = part.Left[i] * gain, r = part.Right[i] * gain;
                peak = Math.Max(peak, (float)Math.Max(Math.Abs(l), Math.Abs(r)));
                _out.Left[i] += (float)l;
                _out.Right[i] += (float)r;
                _room[i] += (float)((l + r) * 0.5 * room);
                _echo[i] += (float)((l + r) * 0.5 * echo);
            }
            Notes.Add($"{name,-18} {loudness} LUFS, peak {peak:0.00}");
        }

        public Stereo Finish()
        {
            Echo();
            Reverberate();
            return _out;
        }

        /// <summary>Bounces between left and right, three sixteenths apart. The room hears it too.</summary>
        private void Echo()
        {
            int gap = (int)(3 * Step * Rate);
            var (left, right) = (new float[gap], new float[gap]);
            double soft = 0;
            for (int i = 0; i < Samples; i++)
            {
                int at = i % gap;
                double l = left[at], r = right[at];
                soft += (r - soft) * 0.4; // every round is duller
                left[at] = (float)(_echo[i] + 0.42 * soft + Hiss(i));
                right[at] = (float)(0.8 * l);
                _out.Left[i] += (float)l;
                _out.Right[i] += (float)r;
                _room[i] += (float)((l + r) * 0.12);
            }
        }

        /// <summary>Eight delays that feed each other, like the walls of a room.</summary>
        private void Reverberate()
        {
            int[] sizes = { 1499, 1777, 2053, 2371, 2689, 3011, 3347, 3671 };
            var lines = sizes.Select(n => new float[n]).ToArray();
            var loss = sizes.Select(n => Math.Pow(10, -3.0 * n / Rate / room)).ToArray();
            var soft = new double[sizes.Length];
            int[] smear = { 113, 337, 557, 797 };
            var smears = smear.Select(n => new float[n]).ToArray();
            for (int i = 0; i < Samples; i++)
            {
                double x = _room[i] + Hiss(i), sum = 0, l = 0, r = 0;
                for (int k = 0; k < smear.Length; k++)
                {
                    int at = i % smear[k];
                    double kept = smears[k][at], into = x + 0.6 * kept;
                    smears[k][at] = (float)into;
                    x = kept - 0.6 * into;
                }
                for (int k = 0; k < sizes.Length; k++)
                {
                    double v = lines[k][i % sizes[k]];
                    soft[k] += (v * loss[k] - soft[k]) * 0.6;
                    sum += soft[k];
                    if (k % 2 == 0) l += k % 4 == 0 ? v : -v;
                    else r += k % 4 == 1 ? v : -v;
                }
                for (int k = 0; k < sizes.Length; k++) lines[k][i % sizes[k]] = (float)(x * 0.5 + soft[k] - sum * 2 / sizes.Length);
                _out.Left[i] += (float)(l * 0.6);
                _out.Right[i] += (float)(r * 0.6);
            }
        }
    }

    /// <summary>Lets low, high or middle tones through. The border can move while it runs.</summary>
    private sealed class Filter(double resonance = 0.707)
    {
        private double _a, _b, _band, _low;

        private void Step(double x, double hz)
        {
            double g = Math.Tan(Math.PI * Math.Min(hz, Rate * 0.45) / Rate), v = x - _b;
            _band = (_a + g * v) / (1 + g * (g + 1 / resonance));
            _low = _b + g * _band;
            _a = 2 * _band - _a;
            _b = 2 * _low - _b;
        }

        public double Low(double x, double hz) { Step(x, hz); return _low; }
        public double Band(double x, double hz) { Step(x, hz); return _band / resonance; }
        public double High(double x, double hz) { Step(x, hz); return x - _band / resonance - _low; }
        /// <summary>Listens without changing anything, so that it can take over without a click.</summary>
        public double Follow(double x, double hz) { Step(x, hz); return x; }
    }

    /// <summary>Turns the sound down just before a peak that would be too loud.</summary>
    private static void Limit(Stereo sound)
    {
        int ahead = Rate / 200; // 5 ms
        var wanted = new double[Samples];
        for (int i = 0; i < Samples; i++) wanted[i] = Math.Min(1, Loudest / Math.Max(1e-9, Math.Max(Math.Abs(sound.Left[i]), Math.Abs(sound.Right[i]))));
        // The lowest gain that the next moments need, reached in a straight line and left slowly
        var queue = new LinkedList<int>();
        double gain = 1;
        var gains = new double[Samples];
        for (int i = Samples - 1; i >= 0; i--)
        {
            while (queue.Count > 0 && wanted[queue.Last!.Value] >= wanted[i]) queue.RemoveLast();
            queue.AddLast(i);
            while (queue.First!.Value > i + ahead) queue.RemoveFirst();
            gains[i] = wanted[queue.First.Value];
        }
        double sum = ahead, release = Math.Exp(-1.0 / (0.12 * Rate));
        var window = new Queue<double>(Enumerable.Repeat(1.0, ahead));
        for (int i = 0; i < Samples; i++)
        {
            gain = gains[i] < gain ? gains[i] : gains[i] + (gain - gains[i]) * release;
            window.Enqueue(gain);
            sum += gain - window.Dequeue();
            double g = Math.Min(sum / ahead, wanted[i]);
            sound.Left[i] = (float)(sound.Left[i] * g);
            sound.Right[i] = (float)(sound.Right[i] * g);
        }
    }

    private void Save(Stereo sound, string path)
    {
        var bytes = new byte[Samples * 4];
        for (int i = 0; i < Samples; i++)
        {
            double fade = Smooth((Samples - i) / (0.6 * Rate));
            // A little noise, or the end of the last chord would turn into steps
            short Round(double v) => (short)Math.Clamp(Math.Round(v * fade * 32767 + _random.NextDouble() - _random.NextDouble()), short.MinValue, short.MaxValue);
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 4), Round(sound.Left[i]));
            BitConverter.TryWriteBytes(bytes.AsSpan(i * 4 + 2), Round(sound.Right[i]));
        }
        using var file = new WaveFileWriter(path, new WaveFormat(Rate, 16, 2));
        file.Write(bytes, 0, bytes.Length); // asks for the length of the file every time, so at once
    }
}

/// <summary>How loud something sounds, in LUFS (ITU-R BS.1770). Silence doesn't count.</summary>
internal static class Loudness
{
    public static double Of(Soundtrack.Stereo sound)
    {
        const int hop = Soundtrack.Rate / 10; // a block has four of them
        var power = new double[sound.Left.Length / hop];
        foreach (var channel in new[] { sound.Left, sound.Right })
        {
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0;
            for (int i = 0; i < power.Length * hop; i++)
            {
                double x = channel[i] + Soundtrack.Hiss(i);
                double y = 1.53512485958697 * x - 2.69169618940638 * x1 + 1.19839281085285 * x2 + 1.69065929318241 * y1 - 0.73248077421585 * y2;
                double z = y - 2 * y1 + y2 + 1.99004745483398 * z1 - 0.99007225036621 * z2;
                (x2, x1, y2, y1, z2, z1) = (x1, x, y1, y, z1, z);
                power[i / hop] += z * z / hop;
            }
        }
        var blocks = Enumerable.Range(0, Math.Max(0, power.Length - 3)).Select(i => (power[i] + power[i + 1] + power[i + 2] + power[i + 3]) / 4).ToList();
        static double Lufs(double p) => -0.691 + 10 * Math.Log10(Math.Max(p, 1e-12));
        blocks.RemoveAll(p => Lufs(p) < -70);
        if (blocks.Count == 0) return -70;
        double gate = Lufs(blocks.Average()) - 10;
        return Lufs(blocks.Where(p => Lufs(p) > gate).Average());
    }
}
