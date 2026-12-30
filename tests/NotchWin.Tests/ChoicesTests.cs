using System.Windows;
using System.Windows.Controls;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin.Tests;

/// <summary>What people chose, also when the file was edited by hand or comes from another version.</summary>
[Collection(WpfThread.Name)]
public class ChoicesTests(WpfThread wpf)
{
    private static string Order(params string[] tabs) => string.Join(' ', Choices.TabOrder(new Settings { Tabs = tabs }));

    [Fact]
    public void The_tabs_are_in_the_order_people_like()
    {
        Assert.Equal("Music Controls Files System Calendar Weather Notifications", string.Join(' ', Choices.TabOrder(new Settings())));
        Assert.Equal("Notifications Music Controls Files System Calendar Weather", Order("Notifications"));
        // One that this version doesn't know, one twice, and one in small letters
        Assert.Equal("Files Music Controls System Calendar Weather Notifications", Order("Stocks", "Files", "Files", null!, "music"));
    }

    [Fact]
    public void Hidden_tabs_are_gone_but_never_all_of_them()
    {
        string Shown(params string[] hidden) => string.Join(' ', Choices.ShownTabs(new Settings { Tabs = new[] { "Weather", "Files" }, HiddenTabs = hidden }));

        Assert.Equal("Weather Music Controls System Calendar", Shown("Files", "Notifications", "Stocks"));
        Assert.Equal(7, Shown(Enum.GetNames<NotchTab>()).Split(' ').Length);
    }

    [Fact]
    public void The_closed_notch_has_what_people_chose_even_if_that_is_nothing()
    {
        string Pill(string[]? chosen, bool hasBattery = true)
        {
            var marks = Choices.PillMarks(new Settings { ClosedNotch = chosen });
            return string.Join(' ', Enum.GetValues<PillMark>().Where(m => Choices.IsInPill(marks, m, hasBattery)));
        }

        Assert.Equal("Battery Clock Weather", Pill(null));
        Assert.Equal("Clock Date Weather", Pill(null, hasBattery: false));
        Assert.Equal("", Pill([]));
        Assert.Equal("Clock Processor", Pill(["processor", "Clock", "Stocks", null!, "Clock"]));
    }

    private static (TilePicker Picker, Border[] Tiles, List<string> Told) Row()
    {
        var tiles = "ABCD".Select(name => new Border { Width = 46, Height = 40, Name = name.ToString() }).ToArray();
        var picker = new TilePicker();
        foreach (var t in tiles) picker.Children.Add(t);
        picker.Measure(new Size(400, 100));
        picker.Arrange(new Rect(picker.DesiredSize));
        var told = new List<string>();
        picker.Reordered += () => told.Add(OrderOf(picker));
        return (picker, tiles, told);
    }

    private static string OrderOf(TilePicker picker) => string.Concat(picker.Order.Cast<Border>().Select(t => t.Name));

    [Fact]
    public void The_order_of_the_tiles_matters_to_the_tab_key_only_among_them() => wpf.Run(() =>
        Assert.Equal(System.Windows.Input.KeyboardNavigationMode.Local, System.Windows.Input.KeyboardNavigation.GetTabNavigation(new TilePicker())));

    [Fact]
    public void A_tile_can_be_dragged_to_another_place() => wpf.Run(() =>
    {
        var (picker, tiles, told) = Row();
        Assert.Equal(new Size(4 * 46 + 3 * 8, 40), picker.DesiredSize);

        picker.Grab(tiles[0], 20);
        Assert.False(picker.DragTo(21)); // a hand that isn't quite still
        Assert.True(picker.DragTo(75));
        Assert.Equal("BACD", OrderOf(picker));
        picker.DragTo(1000);
        Assert.Equal("BCDA", OrderOf(picker));
        picker.DragTo(130);
        Assert.Empty(told); // not before it is dropped
        picker.LetGo();
        Assert.Equal(new[] { "BCAD" }, told);

        picker.UpdateLayout();
        Assert.Equal(new[] { 0.0, 54, 108, 162 }, picker.Order.Select(t => System.Windows.Media.VisualTreeHelper.GetOffset(t).X));
    });

    [Fact]
    public void A_click_or_a_tile_that_comes_back_changes_nothing() => wpf.Run(() =>
    {
        var (picker, tiles, told) = Row();

        picker.Grab(tiles[1], 60);
        picker.LetGo();
        picker.Grab(tiles[1], 60);
        picker.DragTo(200);
        picker.DragTo(60);
        picker.LetGo();
        picker.Grab(null, 500); // between two tiles
        Assert.False(picker.DragTo(100));
        picker.Step(tiles[0], -1);

        Assert.Empty(told);
        Assert.Equal("ABCD", OrderOf(picker));
    });

    [Fact]
    public void The_keyboard_moves_a_tile_too() => wpf.Run(() =>
    {
        var (picker, tiles, told) = Row();

        picker.Step(tiles[3], -1);
        picker.Step(tiles[3], -1);

        Assert.Equal(new[] { "ABDC", "ADBC" }, told);
        Assert.Equal(new[] { 0, 2, 3, 1 }, tiles.Select(System.Windows.Input.KeyboardNavigation.GetTabIndex));
    });
}
