namespace NotchWin;

/// <summary>
/// Turns the loudness of what is playing into bars that move like an equalizer. They follow the real sound, so they jump
/// on a drum and rest in a quiet passage.
/// </summary>
internal sealed class Beat
{
    public const int Bars = 5;
    public const double Rest = 0.16;

    // Each bar sways at its own pace, or they would all move as one
    private static readonly double[] Pace = { 5.1, 7.3, 4.2, 6.4, 8.1 };
    private static readonly double[] Reach = { 0.72, 0.92, 1.0, 0.86, 0.66 };

    private double _time, _loudest = 0.1, _silence;

    public double[] Levels { get; } = Enumerable.Repeat(Rest, Bars).ToArray();

    public bool AtRest => Levels.All(l => l <= Rest + 0.01);

    /// <param name="loudness">Peak of the sound output, 0 to 1.</param>
    public void Step(double seconds, double loudness, bool playing)
    {
        _time += seconds;
        // Measured against the loudest moment lately, so quiet music moves the bars as well
        _loudest = Math.Max(loudness, Math.Max(0.02, _loudest * Math.Exp(-seconds / 8)));
        _silence = loudness > 0.0005 ? 0 : _silence + seconds;
        // Playing without a sound here: on a phone or a speaker that the player controls
        double level = _silence > 1.5 ? 0.55 : loudness / _loudest;

        for (int i = 0; i < Bars; i++)
        {
            double sway = 0.62 + 0.38 * Math.Sin(_time * Pace[i] + i * 1.7);
            double target = playing ? Rest + (1 - Rest) * Math.Pow(level, 1.3) * Reach[i] * sway : Rest;
            double speed = target > Levels[i] ? 28 : 9; // up at once, down slowly
            Levels[i] += (target - Levels[i]) * (1 - Math.Exp(-speed * seconds));
        }
    }
}
