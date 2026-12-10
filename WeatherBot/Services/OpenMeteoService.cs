using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using WeatherBot.Models;

namespace WeatherBot.Services;

public class OpenMeteoService
{
    private const int ForecastDays = 7;
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly HttpClient _client;

    public OpenMeteoService(HttpClient client)
    {
        _client = client;
    }

    public async Task<City?> FindCityAsync(string query, CancellationToken cancellationToken)
    {
        string url = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=ru&name="
            + Uri.EscapeDataString(query);

        GeocodingResponse? response = await _client.GetFromJsonAsync<GeocodingResponse>(
            url, Options, cancellationToken);

        if (response is null)
        {
            throw new InvalidDataException("Open-Meteo не вернул результаты поиска.");
        }

        City? city = response.Results?.FirstOrDefault();
        if (city is not null && (string.IsNullOrWhiteSpace(city.Name)
            || !double.IsFinite(city.Latitude) || city.Latitude is < -90 or > 90
            || !double.IsFinite(city.Longitude) || city.Longitude is < -180 or > 180))
        {
            throw new InvalidDataException("Open-Meteo вернул некорректные данные города.");
        }

        return city;
    }

    public async Task<WeatherReport> GetWeatherAsync(City city, CancellationToken cancellationToken)
    {
        string coordinates = string.Create(CultureInfo.InvariantCulture,
            $"latitude={city.Latitude}&longitude={city.Longitude}&forecast_days={ForecastDays}");

        string url = "https://api.open-meteo.com/v1/forecast?" + coordinates
            + "&timezone=auto&temperature_unit=celsius&wind_speed_unit=ms"
            + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code"
            + "&daily=temperature_2m_min,temperature_2m_max,precipitation_probability_max,weather_code";

        ForecastResponse? response = await _client.GetFromJsonAsync<ForecastResponse>(
            url, Options, cancellationToken);

        if (response?.Current is not CurrentResponse current || response.Daily is not DailyResponse daily)
        {
            throw new InvalidDataException("Open-Meteo вернул неполный прогноз.");
        }

        CurrentWeather weather = new CurrentWeather(
            current.Temperature, current.ApparentTemperature, current.Humidity,
            current.WindSpeed, current.WeatherCode);

        return new WeatherReport(weather, ReadDays(daily));
    }

    private static List<DailyWeather> ReadDays(DailyResponse daily)
    {
        if (daily.Time?.Length != ForecastDays
            || daily.MinimumTemperature?.Length != ForecastDays
            || daily.MaximumTemperature?.Length != ForecastDays
            || daily.PrecipitationProbabilityMax?.Length != ForecastDays
            || daily.WeatherCode?.Length != ForecastDays)
        {
            throw new InvalidDataException("Open-Meteo вернул неполный прогноз по дням.");
        }

        List<DailyWeather> days = new List<DailyWeather>(ForecastDays);
        for (int index = 0; index < ForecastDays; index++)
        {
            days.Add(new DailyWeather(
                daily.Time[index], daily.MinimumTemperature[index], daily.MaximumTemperature[index],
                daily.PrecipitationProbabilityMax[index], daily.WeatherCode[index]));
        }

        return days;
    }

    private sealed record GeocodingResponse(City[]? Results);

    private sealed record ForecastResponse(CurrentResponse? Current, DailyResponse? Daily);

    private sealed record CurrentResponse(
        [property: JsonPropertyName("temperature_2m")] double? Temperature,
        double? ApparentTemperature,
        [property: JsonPropertyName("relative_humidity_2m")] int? Humidity,
        [property: JsonPropertyName("wind_speed_10m")] double? WindSpeed,
        int? WeatherCode);

    private sealed record DailyResponse(
        DateOnly[]? Time,
        [property: JsonPropertyName("temperature_2m_min")] double?[]? MinimumTemperature,
        [property: JsonPropertyName("temperature_2m_max")] double?[]? MaximumTemperature,
        int?[]? PrecipitationProbabilityMax,
        int?[]? WeatherCode);
}
