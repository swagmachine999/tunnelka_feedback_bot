using System.Text.RegularExpressions;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace TunnelkaFeedbackBot;

public sealed class BotApplication
{
    private readonly TelegramBotClient _bot;
    private readonly TicketStore _tickets;
    private readonly BotErrorLog _errors;
    private readonly long _adminId;
    private readonly UserMessageHandler _users;
    private readonly AdminMessageHandler _admin;

    public BotApplication(TelegramBotClient bot, TicketStore tickets, BotErrorLog errors, long adminId)
    {
        _bot = bot;
        _tickets = tickets;
        _errors = errors;
        _adminId = adminId;
        _users = new UserMessageHandler(bot, tickets, adminId);
        _admin = new AdminMessageHandler(bot, tickets, adminId);
    }

    public async Task RunAsync()
    {
        _bot.OnMessage += HandleMessageAsync;
        _bot.OnUpdate += HandleUpdateAsync;
        _bot.OnError += (exception, source) =>
        {
            _errors.Record(exception);
            return Task.CompletedTask;
        };

        Console.WriteLine("Бот запущен.");
        await Task.Delay(Timeout.Infinite);
    }

    private Task HandleMessageAsync(Message message, UpdateType type)
    {
        if (type != UpdateType.Message) return Task.CompletedTask;
        if (message.Chat.Type != ChatType.Private) return Task.CompletedTask;
        return message.Chat.Id == _adminId
            ? _admin.HandleAsync(message)
            : _users.HandleAsync(message);
    }

    private async Task HandleUpdateAsync(Update update)
    {
        var callback = update.CallbackQuery;
        if (callback is null) return;
        if (callback.From.Id != _adminId)
        {
            await _bot.AnswerCallbackQuery(callback.Id, "Недоступно");
            return;
        }

        await _bot.AnswerCallbackQuery(callback.Id);
        await _admin.HandleActionAsync(callback.Data);
    }
}
