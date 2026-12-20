using System.Text.RegularExpressions;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace TunnelkaFeedbackBot;

internal sealed class AdminMessageHandler
{
    private readonly TelegramBotClient _bot;
    private readonly TicketStore _tickets;
    private readonly long _adminId;

    public AdminMessageHandler(TelegramBotClient bot, TicketStore tickets, long adminId)
    {
        _bot = bot;
        _tickets = tickets;
        _adminId = adminId;
    }

    public async Task HandleAsync(Message message)
    {
        if (message.Text == "/start")
        {
            await _bot.SendMessage(_adminId, "Ответь на сообщение обращения, чтобы написать человеку. Кнопки под ним откроют историю или закроют обращение.");
            return;
        }

        var original = message.ReplyToMessage?.Text;
        var match = original is null ? Match.Empty : Regex.Match(original, @"^Обращение #(\d+)");
        if (!match.Success || message.Text is null || !int.TryParse(match.Groups[1].Value, out var id))
        {
            await _bot.SendMessage(_adminId, "Чтобы ответить человеку, нажми «Ответить» на сообщении обращения и напиши текст.");
            return;
        }

        var ticket = _tickets.Get(id);
        if (ticket is null || ticket.ClosedAt is not null)
        {
            await _bot.SendMessage(_adminId, $"Обращение #{id} уже закрыто или удалено.");
            return;
        }

        try
        {
            await _bot.SendMessage(ticket.UserId, $"Ответ по обращению #{id}:\n\n{message.Text}");
            _tickets.AddAdminReply(id, message.Text);
            await _bot.SendMessage(_adminId, $"Ответ по обращению #{id} отправлен.");
        }
        catch (Exception exception)
        {
            await _bot.SendMessage(_adminId, $"Не удалось отправить ответ: {exception.Message}");
        }
    }

    public async Task HandleActionAsync(string? data)
    {
        var parts = data?.Split(':', 2);
        if (parts?.Length != 2 || !long.TryParse(parts[1], out var value)) return;

        if (parts[0] == "history")
        {
            var history = _tickets.History(value);
            if (history.Count == 0)
            {
                await _bot.SendMessage(_adminId, "История обращений пуста.");
                return;
            }

            var recent = history.Take(20).ToArray();
            var lines = recent.Select(ticket =>
                $"#{ticket.Id} · {(ticket.ClosedAt is null ? "открыто" : "закрыто")} · {ticket.CreatedAt.ToLocalTime():dd.MM.yyyy} · {ticket.Messages.Count} сообщений");
            var rows = recent.Select(ticket => new[] { InlineKeyboardButton.WithCallbackData($"Открыть #{ticket.Id}", $"ticket:{ticket.Id}") }).ToList();
            rows.Add([InlineKeyboardButton.WithCallbackData("Удалить историю", $"delete:{value}")]);
            await _bot.SendMessage(_adminId, $"История пользователя {value} (последние {recent.Length} из {history.Count}):\n\n{string.Join("\n", lines)}",
                replyMarkup: new InlineKeyboardMarkup(rows));
            return;
        }

        if (parts[0] == "delete")
        {
            await _bot.SendMessage(_adminId, $"Удалить все обращения пользователя {value}?",
                replyMarkup: new InlineKeyboardMarkup(InlineKeyboardButton.WithCallbackData("Да, удалить", $"confirmdelete:{value}")));
            return;
        }

        if (parts[0] == "confirmdelete")
        {
            var count = _tickets.DeleteHistory(value);
            await _bot.SendMessage(_adminId, $"Удалено обращений: {count}.");
            return;
        }

        if (value is < 1 or > int.MaxValue) return;
        var id = (int)value;
        if (parts[0] == "ticket")
        {
            var ticket = _tickets.Get(id);
            if (ticket is null) return;
            var transcript = string.Join("\n\n", ticket.Messages.Select(m => $"{(m.FromAdmin ? "Админ" : "Пользователь")} · {m.SentAt.ToLocalTime():dd.MM HH:mm}\n{m.Text}"));
            if (transcript.Length > 3500) transcript = "…" + transcript[^3500..];
            await _bot.SendMessage(_adminId, $"Обращение #{id}\n{transcript}",
                replyMarkup: ticket.ClosedAt is null
                    ? new InlineKeyboardMarkup(InlineKeyboardButton.WithCallbackData("Закрыть", $"close:{id}"))
                    : null);
            return;
        }

        if (parts[0] == "close")
        {
            var ticket = _tickets.Close(id);
            if (ticket is null)
            {
                await _bot.SendMessage(_adminId, $"Обращение #{id} уже закрыто или удалено.");
                return;
            }

            await _bot.SendMessage(_adminId, $"Обращение #{id} закрыто.");
            try
            {
                await _bot.SendMessage(ticket.UserId, $"Обращение #{id} закрыто. Если понадобится помощь, напиши снова — будет создано новое обращение.");
            }
            catch (Exception exception)
            {
                await _bot.SendMessage(_adminId, $"Не удалось уведомить пользователя: {exception.Message}");
            }
        }
    }
}
