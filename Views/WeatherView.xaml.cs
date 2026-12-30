using System.Windows;
using System.Windows.Controls;
using NotchWin.Services;

namespace NotchWin.Views;

internal sealed partial class WeatherView : UserControl
{
    public event Action? ChooseCity, TurnOnLocation;

    public WeatherView() => InitializeComponent();

    public void Show(WeatherService w, bool fahrenheit)
    {
        Forecast.Visibility = w.HasData ? Visibility.Visible : Visibility.Hidden;
        Missing.Visibility = w.HasData ? Visibility.Hidden : Visibility.Visible;
        if (!w.HasData)
        {
            (MissingTitle.Text, MissingText.Text) = w.Gap switch
            {
                WeatherGap.NoLocation => ("Where should the forecast be for?",
                    "The location is turned off in Windows, so NotchWin doesn't know where you are."),
                WeatherGap.Offline => ("No forecast right now",
                    "The weather service can't be reached. NotchWin keeps trying; check the internet connection if this stays."),
                _ => ("Getting the forecast", "This takes a moment."),
            };
            MissingButtons.Visibility = w.Gap == WeatherGap.NoLocation ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        CityText.Text = w.City;
        TemperatureText.Text = Formatting.Degrees(w.Temperature, fahrenheit);
        ConditionText.Text = w.Condition;
        RangeText.Text = $"High {Formatting.Degrees(w.High, fahrenheit)}, low {Formatting.Degrees(w.Low, fahrenheit)}";
        Hours.Show(w.Hourly, fahrenheit);
        UvText.Text = $"{Math.Round(w.UvIndex):0}, {UvLevel(w.UvIndex)}";
        WindText.Text = Formatting.Wind(w.WindKmh, fahrenheit);
        HumidityText.Text = w.Humidity + "%";
    }

    /// <summary>The levels of the World Health Organization, for the number that is shown.</summary>
    internal static string UvLevel(double uv) => Math.Round(uv) switch { < 3 => "low", < 6 => "moderate", < 8 => "high", < 11 => "very high", _ => "extreme" };

    private void ChooseCity_Click(object sender, RoutedEventArgs e) => ChooseCity?.Invoke();
    private void TurnOnLocation_Click(object sender, RoutedEventArgs e) => TurnOnLocation?.Invoke();
}
