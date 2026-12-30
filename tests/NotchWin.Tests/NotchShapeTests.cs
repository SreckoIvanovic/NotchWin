using System.Windows;

namespace NotchWin.Tests;

public class NotchShapeTests
{
    [Fact]
    public void Reaches_from_ear_to_ear_and_down_to_its_height()
    {
        var bounds = NotchShape.Create(left: 50, width: 580, height: 214, corner: 34, ear: 12).Bounds;

        Assert.Equal(38, bounds.Left, tolerance: 0.01);
        Assert.Equal(642, bounds.Right, tolerance: 0.01);
        Assert.Equal(0, bounds.Top, tolerance: 0.01);
        Assert.Equal(214, bounds.Bottom, tolerance: 0.01);
    }

    [Fact]
    public void Is_round_at_the_bottom_and_straight_at_the_top()
    {
        var shape = NotchShape.Create(left: 0, width: 580, height: 214, corner: 34, ear: 12);

        Assert.True(shape.FillContains(new Point(290, 100)));
        Assert.True(shape.FillContains(new Point(1, 100)));
        Assert.True(shape.FillContains(new Point(-6, 0.5)));  // the ear
        Assert.False(shape.FillContains(new Point(-6, 8)));   // beneath the ear
        Assert.False(shape.FillContains(new Point(4, 210)));  // bottom left
        Assert.False(shape.FillContains(new Point(576, 210)));
    }

    [Theory]
    [InlineData(244, 34, 15, 7)] // the pill
    [InlineData(80, 24, 15, 7)]
    [InlineData(80, 24, 60, 40)] // far more rounding than there is room for
    public void A_small_one_stays_inside_its_box(double width, double height, double corner, double ear)
    {
        var bounds = NotchShape.Create(0, width, height, corner, ear).Bounds;

        Assert.Equal(height, bounds.Height, tolerance: 0.01);
        Assert.InRange(bounds.Width, width, width + 2 * height / 3 + 0.01);
    }
}
