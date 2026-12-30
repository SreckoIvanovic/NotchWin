using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NotchWin.Controls;

/// <summary>Lets a list fade out where there is more to scroll to, instead of cutting a row in half.</summary>
internal static class EdgeFade
{
    private const double Depth = 20;

    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached("IsOn", typeof(bool), typeof(EdgeFade),
        new PropertyMetadata(false, (d, _) => ((ScrollViewer)d).ScrollChanged += (s, _) => Update((ScrollViewer)s)));

    public static void SetIsOn(ScrollViewer e, bool value) => e.SetValue(IsOnProperty, value);
    public static bool GetIsOn(ScrollViewer e) => (bool)e.GetValue(IsOnProperty);

    private static void Update(ScrollViewer list)
    {
        // The scroll bar hangs out at the side and would be cut off by a mask, so only the content gets one
        if (VisualTreeHelper.GetChildrenCount(list) == 0 || ((Panel)VisualTreeHelper.GetChild(list, 0)).Children[0] is not ScrollContentPresenter content) return;
        double height = Math.Max(1, list.ViewportHeight), above = list.VerticalOffset, below = list.ScrollableHeight - above;
        if (above < 1 && below < 1) { content.OpacityMask = null; return; }

        Color Edge(double hidden) => Color.FromArgb((byte)(255 * (1 - Math.Clamp(hidden / Depth, 0, 1))), 255, 255, 255);
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, height), MappingMode = BrushMappingMode.Absolute };
        mask.GradientStops.Add(new GradientStop(Edge(above), 0));
        mask.GradientStops.Add(new GradientStop(Colors.White, Depth / height));
        mask.GradientStops.Add(new GradientStop(Colors.White, 1 - Depth / height));
        mask.GradientStops.Add(new GradientStop(Edge(below), 1));
        mask.Freeze();
        content.OpacityMask = mask;
    }
}
