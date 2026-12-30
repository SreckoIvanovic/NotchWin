using System.Globalization;
using System.Text.Json;
using NotchWin.Services;

namespace NotchWin.Tests;

public class WeatherServiceTests
{
    /// <summary>A forecast in Open-Meteo's format: 48 hours from midnight, where hour i has temperature i.</summary>
    private static string Forecast(string now = "2026-12-22T14:30", string uv = "1.35")
    {
        var midnight = DateTime.Parse(now, CultureInfo.InvariantCulture).Date;
        var hours = Enumerable.Range(0, 48).ToArray();
        string Join(Func<int, string> f) => string.Join(",", hours.Select(f));
        return $$"""
            {
              "current": {
                "time": "{{now}}", "temperature_2m": -2.6, "weather_code": 73, "is_day": 1,
                "relative_humidity_2m": 86.5, "wind_speed_10m": 11.2
              },
              "hourly": {
                "time": [{{Join(h => $"\"{midnight.AddHours(h):yyyy-MM-ddTHH:mm}\"")}}],
                "temperature_2m": [{{Join(h => $"{h}.5")}}],
                "weather_code": [{{Join(h => h == 15 ? "95" : "0")}}],
                "is_day": [{{Join(h => h % 24 is >= 7 and < 16 ? "1" : "0")}}]
              },
              "daily": {
                "temperature_2m_max": [1.4, 3.0], "temperature_2m_min": [-5.1, -1.0], "uv_index_max": [{{uv}}, 1.0]
              }
            }
            """;
    }

    [Fact]
    public void Reads_the_current_weather_and_todays_range()
    {
        var w = new WeatherService();
        Assert.False(w.HasData);

        w.Apply(Forecast());

        Assert.True(w.HasData);
        Assert.Equal(-2.6, w.Temperature);
        Assert.Equal(WeatherKind.Snow, w.Kind);
        Assert.Equal("Snow", w.Condition);
        Assert.True(w.IsDay);
        Assert.Equal(1.4, w.High);
        Assert.Equal(-5.1, w.Low);
        Assert.Equal(11.2, w.WindKmh);
        Assert.Equal(1.35, w.UvIndex);
    }

    [Fact]
    public void Hourly_forecast_starts_with_the_current_weather()
    {
        var w = new WeatherService();

        w.Apply(Forecast(now: "2026-12-22T14:30"));

        Assert.Equal(new[] { 14, 15, 16, 17, 18, 19, 20, 21 }, w.Hourly.Select(h => h.Time.Hour));
        // The forecast for this hour says 14.5° and clear, but it is -2.6° and snowing
        Assert.Equal((-2.6, WeatherKind.Snow), (w.Hourly[0].Temp, w.Hourly[0].Kind));
        Assert.Equal((15.5, WeatherKind.Thunder), (w.Hourly[1].Temp, w.Hourly[1].Kind));
        Assert.True(w.Hourly[1].IsDay);
        Assert.False(w.Hourly[2].IsDay);
    }

    [Fact]
    public void Hourly_forecast_continues_past_midnight()
    {
        var w = new WeatherService();

        w.Apply(Forecast(now: "2026-12-31T22:05"));

        Assert.Equal(new[] { 22, 23, 0, 1, 2, 3, 4, 5 }, w.Hourly.Select(h => h.Time.Hour));
        Assert.Equal(new DateTime(2027, 1, 1), w.Hourly[2].Time);
    }

    [Fact]
    public void The_range_of_the_day_includes_what_it_is_now()
    {
        var w = new WeatherService();

        w.Apply(Forecast().Replace("\"temperature_2m\": -2.6", "\"temperature_2m\": 4.0"));
        Assert.Equal((4.0, -5.1), (w.High, w.Low));

        w.Apply(Forecast().Replace("\"temperature_2m\": -2.6", "\"temperature_2m\": -8.0"));
        Assert.Equal((1.4, -8.0), (w.High, w.Low));
    }

    [Fact]
    public void Missing_uv_index_counts_as_zero()
    {
        var w = new WeatherService();

        w.Apply(Forecast(uv: "null"));

        Assert.Equal(0, w.UvIndex);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("sl-SI")]
    public void Decimal_comma_languages_do_not_change_the_numbers(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var w = new WeatherService();

            w.Apply(Forecast());

            Assert.Equal(-2.6, w.Temperature);
            Assert.Equal(WeatherService.Hours, w.Hourly.Count);
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void An_error_page_instead_of_json_is_reported_to_the_caller()
    {
        var w = new WeatherService();

        Assert.ThrowsAny<JsonException>(() => w.Apply("<html>502 Bad Gateway</html>"));
        Assert.False(w.HasData);
    }

    [Theory]
    [InlineData(0, WeatherKind.Clear, "Clear")]
    [InlineData(1, WeatherKind.PartlyCloudy, "Mostly clear")]
    [InlineData(2, WeatherKind.PartlyCloudy, "Partly cloudy")]
    [InlineData(3, WeatherKind.Cloudy, "Cloudy")]
    [InlineData(48, WeatherKind.Fog, "Fog")]
    [InlineData(53, WeatherKind.Rain, "Drizzle")]
    [InlineData(65, WeatherKind.Rain, "Rain")]
    [InlineData(67, WeatherKind.Rain, "Freezing rain")]
    [InlineData(77, WeatherKind.Snow, "Snow")]
    [InlineData(81, WeatherKind.Rain, "Rain showers")]
    [InlineData(86, WeatherKind.Snow, "Snow showers")]
    [InlineData(99, WeatherKind.Thunder, "Thunderstorm")]
    [InlineData(42, WeatherKind.Cloudy, "Cloudy")] // not a code Open-Meteo sends
    public void Weather_codes_map_to_an_icon_and_a_description(int code, WeatherKind kind, string text)
    {
        Assert.Equal(kind, WeatherService.FromWmo(code));
        Assert.Equal(text, WeatherService.Describe(code));
    }
}
