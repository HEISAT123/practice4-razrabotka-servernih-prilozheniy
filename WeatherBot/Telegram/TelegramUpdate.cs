using System.Text.Json.Serialization;

namespace WeatherBot.Telegram;

public record TelegramUpdate([property: JsonPropertyName("update_id")] long Id, TelegramMessage? Message);
