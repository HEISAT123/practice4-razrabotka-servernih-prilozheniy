namespace WeatherBot.Models;

public record DailyWeather(
    DateOnly Date,
    double? MinimumTemperature,
    double? MaximumTemperature,
    int? PrecipitationProbability,
    int? WeatherCode);
