using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace TunnelkaFeedbackBot;

internal sealed class UserMessageHandler
{
    private readonly TelegramBotClient _bot;
    private readonly TicketStore _tickets;
    private readonly long _adminId;

    public UserMessageHandler(TelegramBotClient bot, TicketStore tickets, long adminId)
    {
        _bot = bot;
        _tickets = tickets;
        _adminId = adminId;
    }

    public async Task HandleAsync(Message message)
    {
        if (message.Text == "/start")
        {
            await _bot.SendMessage(message.Chat.Id, "Привет! Напиши вопрос, предложение или расскажи о проблеме с Tunnelka. Ответ придёт сюда.");
            return;
        }

        if (message.Text is null)
        {
            await _bot.SendMessage(message.Chat.Id, "Пока я принимаю только текст.");
            return;
        }

        var name = message.From?.Username is { } username ? "@" + username : message.From?.FirstName ?? "без имени";
        var result = _tickets.AddUserMessage(message.Chat.Id, name, message.Text);
        if (result.Ticket is null)
        {
            await _bot.SendMessage(message.Chat.Id, $"Новое обращение можно создать через {Math.Ceiling(result.RetryAfter.TotalMinutes)} мин. Подожди немного.");
            return;
        }

        var ticket = result.Ticket;
        var heading = $"Обращение #{ticket.Id}\nОт {name}\nid: {message.Chat.Id}";
        var body = message.Text.Length > 3500 ? message.Text[..3500] + "…" : message.Text;
        var actions = new InlineKeyboardMarkup(new[]
        {
            InlineKeyboardButton.WithCallbackData("История", $"history:{message.Chat.Id}"),
            InlineKeyboardButton.WithCallbackData("Закрыть", $"close:{ticket.Id}")
        });
        await _bot.SendMessage(_adminId, $"{heading}\n\n{body}", replyMarkup: actions);
        await _bot.SendMessage(message.Chat.Id, result.Created
            ? $"Обращение #{ticket.Id} создано. Ожидай ответа здесь, в чате."
            : $"Сообщение добавлено к обращению #{ticket.Id}.");
    }
}
