using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace NotchWin.Services;

public enum WeatherKind { Clear, PartlyCloudy, Cloudy, Fog, Rain, Snow, Thunder }

/// <summary>Why there is no weather to show (yet).</summary>
public enum WeatherGap { None, Loading, NoLocation, Offline }

public sealed record HourForecast(DateTime Time, double Temp, WeatherKind Kind, bool IsDay);

public sealed class WeatherService
{
    public const int Hours = 8;

    private static readonly HttpClient SharedHttp = CreateClient();
    private readonly HttpClient _http;
    private readonly Func<Task<(double Lat, double Lon)?>> _locate;
    private readonly Func<DateTime> _now;
    private (double Lat, double Lon)? _loc;
    private string _locFor = "";
    private string? _askedFor;
    private DateTime _locatedAt, _loadedAt;
    private int _request;

    /// <summary>A laptop travels, so the Windows location is looked up again now and then.</summary>
    private static readonly TimeSpan LocationValidity = TimeSpan.FromHours(1);

    /// <summary>Weather this old says nothing about now, so it is better to show none.</summary>
    private static readonly TimeSpan Validity = TimeSpan.FromHours(3);

    public WeatherService() : this(SharedHttp) { }

    internal WeatherService(HttpClient http, Func<Task<(double Lat, double Lon)?>>? locate = null, Func<DateTime>? now = null)
    {
        _http = http;
        _locate = locate ?? LocateWithWindowsAsync;
        _now = now ?? (() => DateTime.UtcNow);
    }

    public bool HasData { get; private set; }
    public WeatherGap Gap { get; private set; } = WeatherGap.Loading;
    public string City { get; private set; } = "";

    /// <summary>Two letters, e.g. SI; empty when it isn't known.</summary>
    public string Country { get; private set; } = "";
    public bool CountryUsesFahrenheit => Country is "US" or "PR" or "LR" or "BS" or "BZ" or "KY" or "PW";

    public double Temperature { get; private set; }
    public WeatherKind Kind { get; private set; }
    public string Condition { get; private set; } = "";
    public bool IsDay { get; private set; } = true;
    public double High { get; private set; }
    public double Low { get; private set; }
    public int Humidity { get; private set; }
    public double WindKmh { get; private set; }
    public double UvIndex { get; private set; }
    public List<HourForecast> Hourly { get; private set; } = new();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NotchWin/1.0 (personal desktop widget)");
        return c;
    }

    /// <summary>Forgets where the PC was, e.g. after it wakes up somewhere else. The weather stays until there is a new one.</summary>
    public void LocationMayHaveChanged() => _locatedAt = DateTime.MinValue;

    public async Task<bool> RefreshAsync(string? city)
    {
        int request = ++_request;
        city = city?.Trim() ?? "";
        try
        {
            if (_loc == null || _locFor != city)
            {
                HasData = false; // what is loaded belongs to the previous city
                if (_askedFor != city) Gap = WeatherGap.Loading; // a retry keeps saying what is wrong
                _askedFor = city;
                var place = await ResolveLocationAsync(city);
                if (request != _request) return HasData; // the city changed meanwhile: the newer refresh takes over
                if (place is not { } found) { Gap = WeatherGap.NoLocation; return false; }
                (_loc, _locFor, _locatedAt) = ((found.Lat, found.Lon), city, _now());
                (City, Country) = (found.Name, found.Country);
            }
            else if (city.Length == 0 && _now() - _locatedAt > LocationValidity)
            {
                await FollowMovesAsync();
                if (request != _request) return HasData;
            }

            var loc = _loc.Value;
            var url = string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:F2}&longitude={1:F2}" +
                "&current=temperature_2m,weather_code,is_day,relative_humidity_2m,wind_speed_10m" +
                "&hourly=temperature_2m,weather_code,is_day" +
                "&daily=temperature_2m_max,temperature_2m_min,uv_index_max" +
                "&timezone=auto&forecast_days=2",
                loc.Lat, loc.Lon);
            var json = await _http.GetStringAsync(url);
            if (request != _request) return HasData;
            Apply(json);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("The weather could not be loaded", ex);
            if (request != _request) return false;
            if (_now() - _loadedAt > Validity) HasData = false;
            if (!HasData) Gap = WeatherGap.Offline;
            return false;
        }
    }

    /// <summary>Keeps the last known place when Windows can't tell the new one.</summary>
    private async Task FollowMovesAsync()
    {
        _locatedAt = _now();
        if (await _locate() is not { } now || _loc is not { } before) return;
        // Only the ~1 km that is sent anyway counts, so sitting still never asks for the city's name again
        bool moved = Math.Round(now.Lat, 2) != Math.Round(before.Lat, 2) || Math.Round(now.Lon, 2) != Math.Round(before.Lon, 2);
        if (!moved && City != Unnamed) return;
        int request = _request;
        var here = await NameAsync(now);
        if (request == _request) (_loc, City, Country) = (now, here.Name, here.Country);
    }

    private const string Unnamed = "My location";

    internal void Apply(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var cur = root.GetProperty("current");
        Temperature = cur.GetProperty("temperature_2m").GetDouble();
        int code = cur.GetProperty("weather_code").GetInt32();
        Kind = FromWmo(code);
        Condition = Describe(code);
        IsDay = cur.GetProperty("is_day").GetInt32() == 1;
        Humidity = (int)Math.Round(cur.GetProperty("relative_humidity_2m").GetDouble());
        WindKmh = cur.GetProperty("wind_speed_10m").GetDouble();
        var nowLocal = DateTime.Parse(cur.GetProperty("time").GetString()!, CultureInfo.InvariantCulture);

        // The day's range is a forecast; what it is right now can lie outside of it
        var daily = root.GetProperty("daily");
        High = Math.Max(Temperature, daily.GetProperty("temperature_2m_max")[0].GetDouble());
        Low = Math.Min(Temperature, daily.GetProperty("temperature_2m_min")[0].GetDouble());
        UvIndex = daily.GetProperty("uv_index_max")[0].ValueKind == JsonValueKind.Number
            ? daily.GetProperty("uv_index_max")[0].GetDouble() : 0;

        var hourly = root.GetProperty("hourly");
        var times = hourly.GetProperty("time");
        var temps = hourly.GetProperty("temperature_2m");
        var codes = hourly.GetProperty("weather_code");
        var days = hourly.GetProperty("is_day");
        var list = new List<HourForecast>();
        var thisHour = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, nowLocal.Hour, 0, 0);
        for (int i = 0; i < times.GetArrayLength() && list.Count < Hours; i++)
        {
            var t = DateTime.Parse(times[i].GetString()!, CultureInfo.InvariantCulture);
            if (t < thisHour) continue;
            // "Now" is the current weather, not what was forecast for this hour: the two differ often enough to look wrong
            list.Add(t == thisHour
                ? new HourForecast(t, Temperature, Kind, IsDay)
                : new HourForecast(t, temps[i].GetDouble(), FromWmo(codes[i].GetInt32()), days[i].GetInt32() == 1));
        }
        Hourly = list;

        HasData = true;
        Gap = WeatherGap.None;
        _loadedAt = _now();
    }

    internal sealed record Place(double Lat, double Lon, string Name, string Country);

    /// <summary>Null when no such city exists; throws when the lookup itself fails (e.g. offline).</summary>
    internal async Task<Place?> FindCityAsync(string city)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&name=" + Uri.EscapeDataString(city);
        using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("results", out var res) || res.GetArrayLength() == 0) return null;
        return new Place(res[0].GetProperty("latitude").GetDouble(), res[0].GetProperty("longitude").GetDouble(),
            Text(res[0], "name") ?? city, Text(res[0], "country_code")?.ToUpperInvariant() ?? "");
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.GetString() is { Length: > 0 } s ? s : null;

    private async Task<Place?> ResolveLocationAsync(string city)
    {
        // Offline this throws and the refresh is retried, instead of settling for the Windows location
        if (city.Length > 0 && await FindCityAsync(city) is { } place) return place;
        return await _locate() is { } here ? await NameAsync(here) : null;
    }

    /// <summary>Null when the location is turned off in Windows or can't be determined.</summary>
    private static async Task<(double Lat, double Lon)?> LocateWithWindowsAsync()
    {
        try
        {
            if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed) return null;
            var g = new Geolocator { DesiredAccuracy = PositionAccuracy.Default };
            var p = (await g.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(15))).Coordinate.Point.Position;
            return (p.Latitude, p.Longitude);
        }
        catch (Exception ex)
        {
            Log.Error("The Windows location is not available", ex);
            return null;
        }
    }

    private async Task<Place> NameAsync((double Lat, double Lon) loc)
    {
        try
        {
            var url = string.Format(CultureInfo.InvariantCulture,
                "https://nominatim.openstreetmap.org/reverse?format=json&zoom=10&accept-language=en&lat={0:F2}&lon={1:F2}",
                loc.Lat, loc.Lon);
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(url));
            if (doc.RootElement.TryGetProperty("address", out var a))
                return new Place(loc.Lat, loc.Lon,
                    new[] { "city", "town", "village", "municipality", "county" }.Select(key => Text(a, key)).FirstOrDefault(s => s != null) ?? Unnamed,
                    Text(a, "country_code")?.ToUpperInvariant() ?? "");
        }
        catch (Exception ex) { Log.Error("The name of the city could not be looked up", ex); }
        return new Place(loc.Lat, loc.Lon, Unnamed, "");
    }

    internal static WeatherKind FromWmo(int code) => code switch
    {
        0 => WeatherKind.Clear,
        1 or 2 => WeatherKind.PartlyCloudy,
        3 => WeatherKind.Cloudy,
        45 or 48 => WeatherKind.Fog,
        >= 51 and <= 67 => WeatherKind.Rain,
        >= 80 and <= 82 => WeatherKind.Rain,
        >= 71 and <= 77 => WeatherKind.Snow,
        85 or 86 => WeatherKind.Snow,
        >= 95 => WeatherKind.Thunder,
        _ => WeatherKind.Cloudy,
    };

    internal static string Describe(int code) => code switch
    {
        0 => "Clear",
        1 => "Mostly clear",
        2 => "Partly cloudy",
        3 => "Cloudy",
        45 or 48 => "Fog",
        >= 51 and <= 57 => "Drizzle",
        66 or 67 => "Freezing rain",
        >= 61 and <= 65 => "Rain",
        >= 80 and <= 82 => "Rain showers",
        >= 71 and <= 77 => "Snow",
        85 or 86 => "Snow showers",
        >= 95 => "Thunderstorm",
        _ => "Cloudy",
    };
}
