using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using NotchWin.Services;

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
        VersionText.Text = "NotchWin " + Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        CityBox.Text = settings.City;
    }

    /// <summary>Updates the switches, e.g. after a change in the notch's menu. Text being typed is left alone.</summary>
    /// <param name="fahrenheit">The unit in use, also when it wasn't chosen here but goes by the country.</param>
    public void ShowValues(Settings settings, bool fahrenheit)
    {
        AutoStartSwitch.IsChecked = settings.AutoStart;
        AutoHideSwitch.IsChecked = settings.AutoHide;
        BannersSwitch.IsChecked = settings.Banners;
        MusicSwitch.IsChecked = settings.MusicInPill;
        FahrenheitSwitch.IsChecked = fahrenheit;
    }

    /// <summary>For people who came here to choose a city.</summary>
    public void FocusCity()
    {
        CityBox.Focus();
        CityBox.SelectAll();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        int dark = 1;
        NativeMethods.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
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

    private void Music_Click(object sender, RoutedEventArgs e)
    {
        bool on = MusicSwitch.IsChecked == true;
        _change(s => s.MusicInPill = on);
    }

    private void Fahrenheit_Click(object sender, RoutedEventArgs e)
    {
        bool on = FahrenheitSwitch.IsChecked == true;
        _change(s => s.Fahrenheit = on);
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
