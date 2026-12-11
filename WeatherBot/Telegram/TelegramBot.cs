using System.Net;
using System.Text.Json;
using WeatherBot.Services;

namespace WeatherBot.Telegram;

public class TelegramBot
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private readonly TelegramClient _telegram;
    private readonly WeatherCommandHandler _commands;

    public TelegramBot(TelegramClient telegram, WeatherCommandHandler commands)
    {
        _telegram = telegram;
        _commands = commands;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        string? username = null;
        long? offset = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (username is null)
                {
                    username = await _telegram.GetUsernameAsync(cancellationToken);
                    Console.WriteLine($"Бот @{username} запущен. Для остановки нажмите Ctrl+C.");
                }

                TelegramUpdate[] updates = await _telegram.GetUpdatesAsync(offset, cancellationToken);
                foreach (TelegramUpdate update in updates)
                {
                    await HandleUpdateAsync(update, username, cancellationToken);
                    offset = update.Id + 1;
                }
            }
            catch (TelegramApiException error) when (error.StatusCode is HttpStatusCode.Unauthorized
                or HttpStatusCode.Forbidden or HttpStatusCode.NotFound or HttpStatusCode.Conflict)
            {
                throw;
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException
                or JsonException || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                TimeSpan delay = (error as TelegramApiException)?.RetryAfter ?? RetryDelay;
                Console.Error.WriteLine($"{DescribeRequestError(error)} Повтор через {delay.TotalSeconds:0} с.");
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    private static string DescribeRequestError(Exception error)
    {
        return error switch
        {
            HttpRequestException { StatusCode: HttpStatusCode.ProxyAuthenticationRequired } =>
                "Прокси требует авторизацию (HTTP 407).",
            HttpRequestException { StatusCode: HttpStatusCode status } =>
                $"Запрос к Telegram завершился с кодом HTTP {(int)status}.",
            HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } =>
                "Ошибка DNS при подключении к api.telegram.org.",
            HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError } =>
                "Не удалось подключиться к api.telegram.org.",
            HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } =>
                "Не удалось установить TLS-соединение с api.telegram.org.",
            HttpRequestException { HttpRequestError: HttpRequestError.ProxyTunnelError } =>
                "Не удалось подключиться к Telegram через прокси.",
            OperationCanceledException => "Истекло время ожидания ответа Telegram.",
            JsonException or InvalidDataException => "Telegram вернул некорректный ответ.",
            _ => "Не удалось получить ответ от Telegram."
        };
    }

    private async Task HandleUpdateAsync(
        TelegramUpdate update, string username, CancellationToken cancellationToken)
    {
        if (update.Message is not { Chat: TelegramChat chat } message)
        {
            return;
        }

        string? answer = await _commands.HandleAsync(
            message.Text, username, chat.Type == "private", cancellationToken);
        if (answer is null)
        {
            return;
        }

        try
        {
            await _telegram.SendMessageAsync(chat.Id, answer, cancellationToken);
        }
        catch (TelegramApiException error) when (error.StatusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.Forbidden)
        {
            Console.Error.WriteLine($"Telegram отклонил отправку сообщения. Код {(int)error.StatusCode.Value}.");
        }
    }
}
