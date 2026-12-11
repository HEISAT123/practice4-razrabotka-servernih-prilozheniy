namespace WeatherBot.Telegram;

public record TelegramMessage(TelegramChat Chat, string? Text);
