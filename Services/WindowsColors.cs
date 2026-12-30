using System.Windows.Media;
using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace NotchWin.Services;

/// <summary>The colors that people have chosen for Windows.</summary>
/// <param name="Light">Whether the taskbar and the Start menu are light. Apps can be set apart from them, but the notch belongs to the screen.</param>
internal readonly record struct WindowsColors(Color Accent, bool Light)
{
    /// <summary>What a new Windows has.</summary>
    public static readonly WindowsColors Default = new(Color.FromRgb(0x00, 0x78, 0xD4), Light: false);

    public static WindowsColors Read()
    {
        try
        {
            var accent = new UISettings().GetColorValue(UIColorType.Accent);
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return new WindowsColors(Color.FromRgb(accent.R, accent.G, accent.B), key?.GetValue("SystemUsesLightTheme") is 1);
        }
        catch (Exception ex)
        {
            Log.Error("The colors of Windows could not be read", ex);
            return Default;
        }
    }
}
