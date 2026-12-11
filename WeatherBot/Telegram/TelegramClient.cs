using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WeatherBot.Telegram;

public class TelegramClient
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _client;

    public TelegramClient(HttpClient client)
    {
        _client = client;
    }

    public async Task<string> GetUsernameAsync(CancellationToken cancellationToken)
    {
        TelegramUser user = await CallAsync<TelegramUser>("getMe", new { }, cancellationToken);
        if (string.IsNullOrWhiteSpace(user.Username))
        {
            throw new InvalidDataException("Telegram не вернул имя бота.");
        }

        return user.Username;
    }

    public Task<TelegramUpdate[]> GetUpdatesAsync(long? offset, CancellationToken cancellationToken)
    {
        return CallAsync<TelegramUpdate[]>(
            "getUpdates",
            new { offset, timeout = 25, allowedUpdates = new[] { "message" } },
            cancellationToken);
    }

    public async Task SendMessageAsync(long chatId, string text, CancellationToken cancellationToken)
    {
        await CallAsync<JsonElement>(
            "sendMessage",
            new { chatId, text, linkPreviewOptions = new { isDisabled = true } },
            cancellationToken);
    }

    private async Task<T> CallAsync<T>(string method, object payload, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync(
            method, payload, Options, cancellationToken);

        TelegramResponse<T>? body;
        try
        {
            body = await response.Content.ReadFromJsonAsync<TelegramResponse<T>>(Options, cancellationToken);
        }
        catch (JsonException) when (!response.IsSuccessStatusCode)
        {
            throw new TelegramApiException(response.StatusCode);
        }

        if (!response.IsSuccessStatusCode || body is { Ok: false, ErrorCode: int })
        {
            HttpStatusCode status = body?.ErrorCode is int errorCode
                ? (HttpStatusCode)errorCode : response.StatusCode;
            TimeSpan? retryAfter = body?.Parameters?.RetryAfter is int seconds && seconds > 0
                ? TimeSpan.FromSeconds(seconds) : response.Headers.RetryAfter?.Delta;

            throw new TelegramApiException(status, retryAfter);
        }

        if (body is not { Ok: true, Result: T result })
        {
            throw new InvalidDataException("Telegram вернул неполный ответ.");
        }

        return result;
    }

    private sealed record TelegramUser(string? Username);

    private sealed record TelegramResponse<T>(
        bool Ok, T? Result, int? ErrorCode, TelegramParameters? Parameters);

    private sealed record TelegramParameters(int? RetryAfter);
}
