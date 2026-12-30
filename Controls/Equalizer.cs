using System.Windows;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>Bars that dance to what is playing.</summary>
internal sealed class Equalizer : FrameworkElement
{
    private const double Bar = 2.6, Gap = 2.2;

    private readonly Beat _beat = new();

    public Equalizer()
    {
        Width = Beat.Bars * Bar + (Beat.Bars - 1) * Gap;
        Height = 15;
        IsHitTestVisible = false;
    }

    public Brush Color
    {
        get => _color;
        set { if (_color != value) { _color = value; InvalidateVisual(); } }
    }
    private Brush _color = Brushes.White;

    public bool AtRest => _beat.AtRest;

    public void Step(double seconds, double loudness, bool playing)
    {
        _beat.Step(seconds, loudness, playing);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        for (int i = 0; i < Beat.Bars; i++)
        {
            double h = Math.Max(Bar, _beat.Levels[i] * ActualHeight);
            dc.DrawRoundedRectangle(Color, null, new Rect(i * (Bar + Gap), (ActualHeight - h) / 2, Bar, h), Bar / 2, Bar / 2);
        }
    }
}
