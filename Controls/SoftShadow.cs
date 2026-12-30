using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace NotchWin.Controls;

/// <summary>
/// The shadow of the notch. Blurring it anew for every frame would take longer than drawing all the rest, so it is blurred
/// once and cut into pieces: the corners stay as they are and only what is straight between them gets longer.
/// </summary>
internal sealed class SoftShadow : FrameworkElement
{
    private const double Blur = 38, Below = 8, Strength = 0.55;
    // The pieces: a corner reaches this far out of the notch and into it, the top this far down. Between them is a bit of
    // straight edge to stretch
    private const int Out = 48, In = 90, Top = 60, Straight = 4;
    // Lower than this the notch has no room for the pieces, so its shadow is smaller as well
    private const double FullHeight = Top + In;

    private static readonly BitmapSource[,] Pieces = Cut(Draw());

    private Rect _notch;

    public SoftShadow()
    {
        IsHitTestVisible = false;
        // Without this the seams between the pieces would show
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.LowQuality);
    }

    public void Follow(Rect notch)
    {
        if (notch == _notch) return;
        _notch = notch;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double scale = Math.Min(1, _notch.Height / FullHeight);
        double[] x = { _notch.Left - Out * scale, _notch.Left + In * scale, _notch.Right - In * scale, _notch.Right + Out * scale };
        double[] y = { 0, Top * scale, _notch.Bottom - In * scale, _notch.Bottom + Out * scale };
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
            {
                if (column == 1 && row < 2) continue; // behind the notch
                dc.DrawImage(Pieces[row, column], new Rect(new Point(x[column], y[row]), new Point(x[column + 1], y[row + 1])));
            }
    }

    private static BitmapSource Draw()
    {
        const int width = 2 * (Out + In) + Straight, height = Top + Straight + In + Out;
        var shape = NotchShape.Create(Out, width - 2 * Out, height - Out, corner: 34, ear: 12);
        var visual = new DrawingVisual { Effect = new BlurEffect { Radius = Blur }, Opacity = Strength, Offset = new Vector(0, Below) };
        using (var dc = visual.RenderOpen()) dc.DrawGeometry(Brushes.Black, null, shape);
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        picture.Freeze();
        return picture;
    }

    private static BitmapSource[,] Cut(BitmapSource picture)
    {
        int[] x = { 0, Out + In, Out + In + Straight, picture.PixelWidth }, y = { 0, Top, Top + Straight, picture.PixelHeight };
        var pieces = new BitmapSource[3, 3];
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
            {
                pieces[row, column] = new CroppedBitmap(picture, new Int32Rect(x[column], y[row], x[column + 1] - x[column], y[row + 1] - y[row]));
                pieces[row, column].Freeze();
            }
        return pieces;
    }
}
