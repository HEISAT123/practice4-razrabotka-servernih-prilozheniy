namespace WeatherBot.Models;

public record WeatherReport(CurrentWeather Current, IReadOnlyList<DailyWeather> Days);
