using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using NotchWin.Controls;
using NotchWin.Services;
using NotchWin.Views;

namespace NotchWin;

/// <summary>Shows the settings; saving and applying them is up to the caller.</summary>
public partial class SettingsWindow : Window
{
    private readonly Action<Action<Settings>> _change;
    private readonly Func<string, Task<string>> _setCity;

    /// <param name="change">Applies and saves one change.</param>
    /// <param name="setCity">Switches the weather to a city (empty = Windows location) and returns what to tell the user.</param>
    public SettingsWindow(Settings settings, Action<Action<Settings>> change, Func<string, Task<string>> setCity)
    {
        InitializeComponent();
        _change = change;
        _setCity = setCity;
        TabTiles.Reordered += () => _change(s => s.Tabs = TabTiles.Order.Select(NameOf).ToArray());
        VersionText.Text = "NotchWin " + Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        CityBox.Text = settings.City;
        MaxHeight = SystemParameters.WorkArea.Height; // on a small display it scrolls
    }

    /// <summary>Updates the switches, e.g. after a change in the notch's menu. Text being typed is left alone.</summary>
    /// <param name="fahrenheit">The unit in use, also when it wasn't chosen here but goes by the country.</param>
    /// <param name="hasBattery">Whether there is one to show in the closed notch.</param>
    public void ShowValues(Settings settings, bool fahrenheit, bool hasBattery)
    {
        AutoStartSwitch.IsChecked = settings.AutoStart;
        AutoHideSwitch.IsChecked = settings.AutoHide;
        BannersSwitch.IsChecked = settings.Banners;
        MessagesSwitch.IsChecked = settings.Messages;
        MusicSwitch.IsChecked = settings.MusicInPill;
        (fahrenheit ? FahrenheitButton : CelsiusButton).IsChecked = true;
        var theme = Themes.Children.Cast<RadioButton>().First(b => NameOf(b) == Choices.ThemeOf(settings).ToString());
        theme.IsChecked = true;
        ThemeName.Text = AutomationProperties.GetName(theme);
        var tiles = TabTiles.Children.Cast<ToggleButton>().ToDictionary(NameOf);
        TabTiles.Order = Choices.TabOrder(settings).Select(tab => tiles[tab.ToString()]).ToList();
        var shown = Choices.ShownTabs(settings);
        foreach (var (name, tile) in tiles) tile.IsChecked = shown.Any(tab => tab.ToString() == name);
        var marks = Choices.PillMarks(settings);
        foreach (ToggleButton chip in PillChips.Children)
        {
            var mark = Enum.Parse<PillMark>(NameOf(chip));
            chip.IsChecked = Choices.IsInPill(marks, mark, hasBattery);
            chip.Visibility = mark == PillMark.Battery && !hasBattery ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The name of a choice in the settings file.</summary>
    private static string NameOf(UIElement choice) => (string)((FrameworkElement)choice).Tag;

    /// <summary>The theme with the color of Windows looks like it here, too.</summary>
    internal void ShowAccent(Color accent) => AccentSwatch.Background = Ink.Of(Fill.Blend(Colors.Black, accent, 0.67));

    /// <summary>For people who came here to choose a city.</summary>
    public void FocusCity()
    {
        CityBox.Focus();
        CityBox.SelectAll();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // A title bar as black as the rest; Windows 10 only knows dark gray
        var hwnd = new WindowInteropHelper(this).Handle;
        int dark = 1, black = 0x000000;
        NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_CAPTION_COLOR, ref black, sizeof(int));
    }

    private void AutoStart_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoStartSwitch.IsChecked == true;
        _change(s => s.AutoStart = on);
    }

    private void AutoHide_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutoHideSwitch.IsChecked == true;
        _change(s => s.AutoHide = on);
    }

    private void Banners_Click(object sender, RoutedEventArgs e)
    {
        bool on = BannersSwitch.IsChecked == true;
        _change(s => s.Banners = on);
    }

    private void Messages_Click(object sender, RoutedEventArgs e)
    {
        bool on = MessagesSwitch.IsChecked == true;
        _change(s => s.Messages = on);
    }

    private void Music_Click(object sender, RoutedEventArgs e)
    {
        bool on = MusicSwitch.IsChecked == true;
        _change(s => s.MusicInPill = on);
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var theme = NameOf((RadioButton)sender);
        _change(s => s.Theme = theme);
    }

    private void Tab_Click(object sender, RoutedEventArgs e)
    {
        var hidden = TabTiles.Children.Cast<ToggleButton>().Where(t => t.IsChecked != true).ToList();
        if (hidden.Count == TabTiles.Children.Count) ((ToggleButton)sender).IsChecked = true; // the last one stays
        else _change(s => s.HiddenTabs = hidden.Select(NameOf).ToArray());
    }

    private void Chip_Click(object sender, RoutedEventArgs e) =>
        _change(s => s.ClosedNotch = PillChips.Children.Cast<ToggleButton>().Where(c => c.IsChecked == true).Select(NameOf).ToArray());

    private void Unit_Click(object sender, RoutedEventArgs e)
    {
        bool fahrenheit = FahrenheitButton.IsChecked == true;
        _change(s => s.Fahrenheit = fahrenheit);
    }

    private async void CityApply_Click(object sender, RoutedEventArgs e)
    {
        CityApply.IsEnabled = false;
        ShowStatus("Looking it up…");
        try { ShowStatus(await _setCity(CityBox.Text.Trim())); }
        catch (Exception ex)
        {
            Log.Write("Changing the city failed: " + ex);
            ShowStatus("Something went wrong. Please try again.");
        }
        finally { CityApply.IsEnabled = true; }
    }

    private void ShowStatus(string text)
    {
        CityStatus.Text = text;
        UIElementAutomationPeer.CreatePeerForElement(CityStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
