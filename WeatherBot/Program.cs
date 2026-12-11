using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using WeatherBot.Services;
using WeatherBot.Telegram;

string? token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")?.Trim();
if (token is null || !Regex.IsMatch(token, @"\A[0-9]+:[A-Za-z0-9_-]+\z"))
{
    Console.Error.WriteLine("Задайте действующий токен бота в переменной TELEGRAM_BOT_TOKEN.");
    return 1;
}

using HttpClient telegramClient = new HttpClient
{
    BaseAddress = new Uri($"https://api.telegram.org/bot{token}/"),
    Timeout = TimeSpan.FromSeconds(45)
};
using HttpClient weatherClient = new HttpClient
{
    Timeout = TimeSpan.FromSeconds(15)
};

OpenMeteoService weather = new OpenMeteoService(weatherClient);
WeatherMessageFormatter formatter = new WeatherMessageFormatter();
WeatherCommandHandler commands = new WeatherCommandHandler(weather, formatter);
TelegramClient telegram = new TelegramClient(telegramClient);
TelegramBot bot = new TelegramBot(telegram, commands);

using CancellationTokenSource shutdown = new CancellationTokenSource();
ConsoleCancelEventHandler onCancel = (_, args) =>
{
    args.Cancel = true;
    shutdown.Cancel();
};
Console.CancelKeyPress += onCancel;

try
{
    await bot.RunAsync(shutdown.Token);
    return 0;
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
    return 0;
}
catch (TelegramApiException error)
{
    string message = error.StatusCode == HttpStatusCode.Conflict
        ? "Telegram сообщил о конфликте. Проверьте, есть ли другой запущенный экземпляр или активный webhook."
        : "Telegram отклонил запрос бота. Проверьте токен в TELEGRAM_BOT_TOKEN.";
    Console.Error.WriteLine(message);
    return 1;
}
finally
{
    Console.CancelKeyPress -= onCancel;
}
