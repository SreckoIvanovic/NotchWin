using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>The album cover. The same one sits in the pill and grows into the music tab.</summary>
internal sealed class CoverArt : FrameworkElement
{
    public const double Small = 22, Alone = 104, Big = 146;

    private static readonly Brush Empty = Ink.Of(0x1F1F23), Note = Ink.Of(0x7E7E87);
    private static readonly Pen Edge = new(Ink.Of(0xFFFFFF, 0.10), 1);
    static CoverArt() => Edge.Freeze();

    private ImageBrush? _now, _before;
    private double _side = Small, _blend = 1;

    public event Action? Click;

    public CoverArt() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    public ImageSource? Picture => _now?.ImageSource;

    public double Side
    {
        get => _side;
        set { if (_side != value) { _side = value; InvalidateVisual(); } }
    }

    /// <summary>0 shows the previous cover, 1 the current one.</summary>
    public double Blend
    {
        get => _blend;
        set { if (_blend != value) { _blend = value; InvalidateVisual(); } }
    }

    public void Show(ImageSource? picture)
    {
        _before = _now;
        _now = picture == null ? null : new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
        _now?.Freeze();
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Click?.Invoke();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double grown = Math.Clamp((Side - Small) / (Big - Small), 0, 1), r = 5.5 + 8.5 * grown;
        var box = new Rect(0, 0, Side, Side);
        double blend = Math.Clamp(Blend, 0, 1);
        if (blend < 1) Draw(dc, _before, box, r, grown);
        if (blend > 0)
        {
            dc.PushOpacity(blend);
            Draw(dc, _now, box, r, grown);
            dc.Pop();
        }
        // Keeps a black cover from melting into the notch
        dc.DrawRoundedRectangle(null, Edge, Rect.Inflate(box, -0.5, -0.5), r - 0.5, r - 0.5);
    }

    private void Draw(DrawingContext dc, ImageBrush? picture, Rect box, double r, double grown)
    {
        dc.DrawRoundedRectangle(picture ?? Empty, null, box, r, r);
        if (picture != null) return;
        var note = Ink.Write("\uE8D6", Ink.Icons, 11 + 33 * grown, Note, this);
        dc.DrawText(note, new Point((box.Width - note.Width) / 2, (box.Height - note.Height) / 2));
    }
}
