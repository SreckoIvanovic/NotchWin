using System.Net;
using System.Net.Http;
using NotchWin.Services;

namespace NotchWin.Tests;

/// <summary>Switching cities, with a stand-in for the Open-Meteo servers.</summary>
public class WeatherCityTests
{
    private sealed class FakeServer : HttpMessageHandler
    {
        public bool ForecastDown, GeocodingDown, NamesDown;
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
                if (NamesDown) throw new HttpRequestException("offline");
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

    // Where Windows says the PC is, and what time it is
    private (double, double)? _here = (46.37, 14.11);
    private DateTime _now = new(2026, 12, 22, 13, 30, 0, DateTimeKind.Utc);
    private int _located;

    public WeatherCityTests() => _weather = new WeatherService(new HttpClient(_server),
        locate: () => { _located++; return Task.FromResult(_here); }, now: () => _now);

    [Fact]
    public async Task Without_a_city_it_uses_the_Windows_location()
    {
        Assert.Equal(WeatherGap.Loading, _weather.Gap);

        Assert.True(await _weather.RefreshAsync(""));

        Assert.Equal(("Bled", "SI", WeatherGap.None), (_weather.City, _weather.Country, _weather.Gap));
        Assert.False(_weather.CountryUsesFahrenheit);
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
    public async Task A_laptop_that_travels_gets_the_weather_of_the_new_place()
    {
        await _weather.RefreshAsync("");
        _here = (40.71, -74.01);

        _now += TimeSpan.FromMinutes(45);
        await _weather.RefreshAsync("");
        Assert.Equal("Bled", _weather.City); // looked up only now and then

        _now += TimeSpan.FromMinutes(30);
        await _weather.RefreshAsync("");
        Assert.Equal(("New York", "US"), (_weather.City, _weather.Country));
        Assert.True(_weather.CountryUsesFahrenheit);
        Assert.Contains(_server.Requests, r => r.Contains("api.open-meteo.com") && r.Contains("latitude=40.71"));
    }

    [Fact]
    public async Task After_waking_up_the_place_is_checked_at_once()
    {
        await _weather.RefreshAsync("");
        _here = (40.71, -74.01);

        _weather.LocationMayHaveChanged();
        Assert.True(_weather.HasData); // the old weather stays until the new one is there
        await _weather.RefreshAsync("");

        Assert.Equal("New York", _weather.City);
    }

    [Fact]
    public async Task Staying_in_place_asks_for_the_name_only_once()
    {
        await _weather.RefreshAsync("");
        for (int i = 0; i < 5; i++)
        {
            _now += TimeSpan.FromHours(2);
            _here = (46.3701 + i * 0.0001, 14.11); // the location is never exactly the same
            await _weather.RefreshAsync("");
        }

        Assert.Equal(6, _located);
        Assert.Single(_server.Requests, r => r.Contains("nominatim"));
    }

    [Fact]
    public async Task A_location_that_gets_lost_keeps_the_last_place()
    {
        await _weather.RefreshAsync("");
        _here = null;
        _now += TimeSpan.FromHours(3);

        Assert.True(await _weather.RefreshAsync(""));

        Assert.Equal("Bled", _weather.City);
    }

    [Fact]
    public async Task A_missing_name_is_looked_up_later()
    {
        _server.NamesDown = true;
        await _weather.RefreshAsync("");
        Assert.Equal("My location", _weather.City);

        _server.NamesDown = false;
        _now += TimeSpan.FromHours(2);
        await _weather.RefreshAsync("");

        Assert.Equal("Bled", _weather.City);
    }

    [Fact]
    public async Task A_chosen_city_never_asks_Windows_where_it_is()
    {
        await _weather.RefreshAsync("Graz");
        _now += TimeSpan.FromHours(3);
        await _weather.RefreshAsync("Graz");

        Assert.Equal(0, _located);
        Assert.Equal("AT", _weather.Country);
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
    public async Task Weather_from_hours_ago_is_not_passed_off_as_todays()
    {
        await _weather.RefreshAsync("Maribor");
        _server.ForecastDown = true;

        _now += TimeSpan.FromHours(4);
        Assert.False(await _weather.RefreshAsync("Maribor"));
        Assert.Equal((false, WeatherGap.Offline), (_weather.HasData, _weather.Gap));

        _server.ForecastDown = false;
        Assert.True(await _weather.RefreshAsync("Maribor"));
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
