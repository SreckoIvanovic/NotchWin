using System.Net;
using System.Net.Http;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>Switching cities, with a stand-in for the Open-Meteo servers.</summary>
public class WeatherCityTests
{
    private sealed class FakeServer : HttpMessageHandler
    {
        public bool ForecastDown, GeocodingDown;
        public TaskCompletionSource? HoldLookupOfGraz;
        public readonly List<string> Requests = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var url = request.RequestUri!.AbsoluteUri;
            lock (Requests) Requests.Add(url);
            if (url.Contains("geocoding"))
            {
                if (GeocodingDown) throw new HttpRequestException("offline");
                if (url.EndsWith("name=Maribor")) return Json(Found("Maribor", 46.55));
                if (url.EndsWith("name=Graz"))
                {
                    if (HoldLookupOfGraz != null) await HoldLookupOfGraz.Task;
                    return Json(Found("Graz", 47.07));
                }
                return Json("""{ "generationtime_ms": 0.5 }""");
            }
            if (url.Contains("nominatim"))
            {
                return Json(url.Contains("lat=40.71")
                    ? """{ "address": { "city": "New York", "country_code": "us" } }"""
                    : """{ "address": { "village": "Bled", "country_code": "si" } }""");
            }
            if (ForecastDown) return new HttpResponseMessage(HttpStatusCode.BadGateway);
            return Json(Forecast(url.Contains("latitude=46.55") ? 5 : 9));
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

        private static string Found(string name, double lat) => FormattableString.Invariant(
            $$"""{ "results": [{ "name": "{{name}}", "latitude": {{lat}}, "longitude": 15.6, "country_code": "{{(name == "Graz" ? "AT" : "SI")}}" }] }""");

        private static string Forecast(int temperature) => $$"""
            {
              "current": { "time": "2026-12-22T14:30", "temperature_2m": {{temperature}}, "weather_code": 0, "is_day": 1,
                           "relative_humidity_2m": 80, "wind_speed_10m": 4 },
              "hourly": { "time": ["2026-12-22T14:00"], "temperature_2m": [1], "weather_code": [0], "is_day": [1] },
              "daily": { "temperature_2m_max": [1], "temperature_2m_min": [0], "uv_index_max": [1] }
            }
            """;
    }

    private readonly FakeServer _server = new();
    private readonly WeatherService _weather;

    // Where Windows says the PC is
    private (double, double)? _here = (46.37, 14.11);

    public WeatherCityTests() => _weather = new WeatherService(new HttpClient(_server),
        locate: () => Task.FromResult(_here));

    [Fact]
    public async Task Without_a_city_it_uses_the_Windows_location()
    {
        Assert.Equal(WeatherGap.Loading, _weather.Gap);

        Assert.True(await _weather.RefreshAsync(""));

        Assert.Equal(("Bled", WeatherGap.None), (_weather.City, _weather.Gap));
    }

    [Fact]
    public async Task Without_a_location_it_says_so_until_there_is_one()
    {
        _here = null;
        Assert.False(await _weather.RefreshAsync(""));
        Assert.Equal(WeatherGap.NoLocation, _weather.Gap);

        var gaps = new List<WeatherGap>();
        _here = (46.37, 14.11);
        _server.ForecastDown = true;
        await _weather.RefreshAsync("");
        gaps.Add(_weather.Gap);
        _server.ForecastDown = false;
        await _weather.RefreshAsync("");
        gaps.Add(_weather.Gap);

        Assert.Equal(new[] { WeatherGap.Offline, WeatherGap.None }, gaps);
    }

    [Fact]
    public async Task A_new_city_is_used_without_a_restart()
    {
        Assert.True(await _weather.RefreshAsync("Maribor"));
        Assert.Equal(("Maribor", 5), (_weather.City, _weather.Temperature));

        Assert.True(await _weather.RefreshAsync("Graz"));
        Assert.Equal(("Graz", 9), (_weather.City, _weather.Temperature));
    }

    [Fact]
    public async Task The_same_city_is_looked_up_only_once()
    {
        await _weather.RefreshAsync("Maribor");
        await _weather.RefreshAsync(" Maribor ");

        Assert.Single(_server.Requests, r => r.Contains("geocoding"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task The_previous_citys_weather_is_not_shown_under_the_new_name(bool forecastDown, bool geocodingDown)
    {
        await _weather.RefreshAsync("Maribor");
        (_server.ForecastDown, _server.GeocodingDown) = (forecastDown, geocodingDown);

        Assert.False(await _weather.RefreshAsync("Graz"));
        Assert.False(_weather.HasData);

        (_server.ForecastDown, _server.GeocodingDown) = (false, false);
        Assert.True(await _weather.RefreshAsync("Graz"));
        Assert.Equal(("Graz", 9), (_weather.City, _weather.Temperature));
    }

    [Fact]
    public async Task A_failed_update_of_the_same_city_keeps_the_last_weather()
    {
        await _weather.RefreshAsync("Maribor");
        _server.ForecastDown = true;

        Assert.False(await _weather.RefreshAsync("Maribor"));
        Assert.True(_weather.HasData);
    }

    [Fact]
    public async Task A_slow_lookup_does_not_overwrite_a_newer_city()
    {
        _server.HoldLookupOfGraz = new TaskCompletionSource();
        var slow = _weather.RefreshAsync("Graz");
        await _weather.RefreshAsync("Maribor");

        _server.HoldLookupOfGraz.SetResult();
        await slow;

        Assert.Equal(("Maribor", 5), (_weather.City, _weather.Temperature));
    }

    [Fact]
    public async Task An_unknown_city_is_told_apart_from_a_failed_lookup()
    {
        Assert.Null(await _weather.FindCityAsync("Mariborr"));

        _server.GeocodingDown = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => _weather.FindCityAsync("Maribor"));
    }
}
