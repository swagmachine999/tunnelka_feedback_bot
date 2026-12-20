using Microsoft.Extensions.Configuration;
using Telegram.Bot;
using TunnelkaFeedbackBot;

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var token = config["Bot:Token"] ?? throw new InvalidOperationException("Не задан Bot:Token");
var adminId = long.Parse(config["Bot:AdminId"] ?? throw new InvalidOperationException("Не задан Bot:AdminId"));
var dataPath = config["Bot:DataPath"] ?? Path.Combine(AppContext.BaseDirectory, "data", "tickets.json");

var bot = new TelegramBotClient(token);
var tickets = new TicketStore(dataPath);
var errors = new BotErrorLog(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dataPath))!, "errors"));
var app = new BotApplication(bot, tickets, errors, adminId);
await app.RunAsync();
