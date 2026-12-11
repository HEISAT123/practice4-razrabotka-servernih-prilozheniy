using System.Globalization;
using WeatherBot.Models;

namespace WeatherBot.Services;

public class WeatherMessageFormatter
{
    private const string Source = "Источник: https://open-meteo.com/";
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");

    public string FormatCurrent(City city, CurrentWeather weather)
    {
        string temperature = FormatTemperature(weather.Temperature);
        string feelsLike = FormatTemperature(weather.FeelsLike);
        string humidity = FormatValue(weather.Humidity, "0", "%");
        string wind = FormatValue(weather.WindSpeed, "0.#", " м/с");

        return $"Сейчас · {FormatCity(city)}\n"
            + $"{DescribeWeather(weather.WeatherCode)}, {temperature}\n"
            + $"Ощущается как {feelsLike}\n"
            + $"Влажность: {humidity}\n"
            + $"Ветер: {wind}\n\n{Source}";
    }

    public string FormatForecast(string title, City city, IEnumerable<DailyWeather> days)
    {
        IEnumerable<string> lines = days.Select(FormatDay);
        return $"{title} · {FormatCity(city)}\n\n{string.Join("\n", lines)}\n\n{Source}";
    }

    private static string FormatDay(DailyWeather day)
    {
        string date = day.Date.ToString("dd.MM, ddd", RussianCulture);
        string minimum = FormatTemperature(day.MinimumTemperature);
        string maximum = FormatTemperature(day.MaximumTemperature);
        string precipitation = FormatValue(day.PrecipitationProbability, "0", "%");

        return $"{date}: {minimum} … {maximum}, {DescribeWeather(day.WeatherCode).ToLower(RussianCulture)}. "
            + $"Вероятность осадков: {precipitation}.";
    }

    private static string FormatCity(City city)
    {
        return string.Join(", ", new[] { city.Name, city.Admin1, city.Country }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string FormatTemperature(double? temperature)
    {
        return FormatValue(temperature, "+0.#;-0.#;0", " °C");
    }

    private static string FormatValue(IFormattable? value, string format, string unit)
    {
        return value is null ? "—" : value.ToString(format, RussianCulture) + unit;
    }

    private static string DescribeWeather(int? code)
    {
        return code switch
        {
            0 => "Ясно",
            1 => "Преимущественно ясно",
            2 => "Переменная облачность",
            3 => "Пасмурно",
            45 or 48 => "Туман",
            51 or 53 or 55 => "Морось",
            56 or 57 => "Переохлаждённая морось",
            61 or 63 or 65 => "Дождь",
            66 or 67 => "Переохлаждённый дождь",
            71 or 73 or 75 => "Снег",
            77 => "Снежные зёрна",
            80 or 81 or 82 => "Ливень",
            85 or 86 => "Снежный заряд",
            95 => "Гроза",
            96 or 99 => "Гроза с градом",
            _ => "Нет описания погоды"
        };
    }
}
