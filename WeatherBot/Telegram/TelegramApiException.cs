using System.Net;

namespace WeatherBot.Telegram;

public class TelegramApiException : HttpRequestException
{
    public TimeSpan? RetryAfter { get; }

    public TelegramApiException(HttpStatusCode statusCode, TimeSpan? retryAfter = null)
        : base($"Telegram API вернул код {(int)statusCode}.", null, statusCode)
    {
        RetryAfter = retryAfter;
    }
}
