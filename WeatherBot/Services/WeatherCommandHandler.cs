using System.Text.Json;
using WeatherBot.Models;

namespace WeatherBot.Services;

public class WeatherCommandHandler
{
    private const string Help = """
        /weather <город> — погода сейчас
        /tomorrow <город> — прогноз на завтра
        /week <город> — прогноз на 7 дней, включая сегодня
        /help — список команд

        Вместо <город> напишите название города без угловых скобок.
        В личном чате можно отправить только название города, чтобы узнать погоду сейчас.
        Для одноимённых городов укажите страну или регион через запятую.
        """;

    private readonly OpenMeteoService _weather;
    private readonly WeatherMessageFormatter _formatter;

    public WeatherCommandHandler(OpenMeteoService weather, WeatherMessageFormatter formatter)
    {
        _weather = weather;
        _formatter = formatter;
    }

    public async Task<string?> HandleAsync(
        string? text, string botUsername, bool isPrivateChat, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return isPrivateChat ? "Отправьте название города или команду /help." : null;
        }

        string command = "/weather";
        string cityQuery = text.Trim();
        if (cityQuery.StartsWith('/'))
        {
            string[] parts = cityQuery.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            string[] commandParts = parts[0].Split('@', 2);
            if (commandParts.Length == 2
                && !string.Equals(commandParts[1], botUsername, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            command = commandParts[0].ToLowerInvariant();
            cityQuery = parts.Length == 2 ? parts[1].Trim() : string.Empty;
        }
        else if (!isPrivateChat)
        {
            return null;
        }

        switch (command)
        {
            case "/start":
                return "Привет! Я покажу погоду в выбранном городе.\n\n" + Help;
            case "/help":
                return Help;
            case "/weather":
            case "/tomorrow":
            case "/week":
                return await GetWeatherReplyAsync(command, cityQuery, cancellationToken);
            default:
                return isPrivateChat ? "Не знаю такой команды. Список команд — /help." : null;
        }
    }

    private async Task<string> GetWeatherReplyAsync(
        string command, string cityQuery, CancellationToken cancellationToken)
    {
        if (cityQuery.Length is < 2 or > 100 || !cityQuery.Any(char.IsLetter)
            || cityQuery.Equals("<город>", StringComparison.OrdinalIgnoreCase))
        {
            return $"Укажите название города после {command} через пробел.";
        }

        try
        {
            City? city = await _weather.FindCityAsync(cityQuery, cancellationToken);
            if (city is null)
            {
                return "Город не найден. Проверьте название или уточните страну или регион.";
            }

            WeatherReport report = await _weather.GetWeatherAsync(city, cancellationToken);
            return command switch
            {
                "/tomorrow" => _formatter.FormatForecast("Завтра", city, new[] { report.Days[1] }),
                "/week" => _formatter.FormatForecast("На 7 дней", city, report.Days),
                _ => _formatter.FormatCurrent(city, report.Current)
            };
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or JsonException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return "Не удалось получить данные о погоде. Попробуйте чуть позже.";
        }
    }
}
