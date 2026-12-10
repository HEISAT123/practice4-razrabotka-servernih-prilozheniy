namespace WeatherBot.Models;

public record CurrentWeather(
    double? Temperature,
    double? FeelsLike,
    int? Humidity,
    double? WindSpeed,
    int? WeatherCode);
