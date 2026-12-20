using System.Text.Json;

namespace TunnelkaFeedbackBot;

public sealed class TicketStore
{
    private static readonly TimeSpan NewTicketInterval = TimeSpan.FromMinutes(3);
    private readonly object _gate = new();
    private readonly string _path;
    private TicketData _data;

    public TicketStore(string path)
    {
        _path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        _data = File.Exists(_path)
            ? JsonSerializer.Deserialize<TicketData>(File.ReadAllText(_path)) ?? throw new InvalidDataException("Пустая база обращений")
            : new TicketData();
        lock (_gate)
            Save();
    }

    public TicketResult AddUserMessage(long userId, string name, string text)
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            var open = _data.Tickets.LastOrDefault(t => t.UserId == userId && t.ClosedAt is null);
            if (open is null)
            {
                if (_data.LastCreatedAt.TryGetValue(userId, out var previous) && now - previous < NewTicketInterval)
                    return new TicketResult(null, false, NewTicketInterval - (now - previous));

                open = new Ticket { Id = ++_data.LastId, UserId = userId, Name = name, CreatedAt = now };
                _data.Tickets.Add(open);
                _data.LastCreatedAt[userId] = now;
            }

            var created = open.Messages.Count == 0;
            open.Name = name;
            open.Messages.Add(new TicketMessage { FromAdmin = false, Text = text, SentAt = now });
            Save();
            return new TicketResult(open, created, TimeSpan.Zero);
        }
    }

    public Ticket? Get(int id)
    {
        lock (_gate)
            return _data.Tickets.FirstOrDefault(t => t.Id == id);
    }

    public IReadOnlyList<Ticket> History(long userId)
    {
        lock (_gate)
            return _data.Tickets.Where(t => t.UserId == userId).OrderByDescending(t => t.Id).ToArray();
    }

    public bool AddAdminReply(int id, string text)
    {
        lock (_gate)
        {
            var ticket = _data.Tickets.FirstOrDefault(t => t.Id == id && t.ClosedAt is null);
            if (ticket is null) return false;
            ticket.Messages.Add(new TicketMessage { FromAdmin = true, Text = text, SentAt = DateTimeOffset.UtcNow });
            Save();
            return true;
        }
    }

    public Ticket? Close(int id)
    {
        lock (_gate)
        {
            var ticket = _data.Tickets.FirstOrDefault(t => t.Id == id && t.ClosedAt is null);
            if (ticket is null) return null;
            ticket.ClosedAt = DateTimeOffset.UtcNow;
            Save();
            return ticket;
        }
    }

    public int DeleteHistory(long userId)
    {
        lock (_gate)
        {
            var deleted = _data.Tickets.RemoveAll(t => t.UserId == userId);
            if (deleted > 0) Save();
            return deleted;
        }
    }

    private void Save()
    {
        var now = DateTimeOffset.UtcNow;
        _data.Tickets.RemoveAll(t => t.ClosedAt is { } closed && closed <= now.AddMonths(-6));
        foreach (var userId in _data.LastCreatedAt.Where(pair => now - pair.Value >= NewTicketInterval).Select(pair => pair.Key).ToArray())
            _data.LastCreatedAt.Remove(userId);
        var backupDirectory = Path.Combine(Path.GetDirectoryName(_path)!, "backups");
        Directory.CreateDirectory(backupDirectory);
        var backup = Path.Combine(backupDirectory, now.ToString("yyyy-MM-dd") + ".json");
        if (File.Exists(_path) && !File.Exists(backup)) File.Copy(_path, backup);
        foreach (var old in Directory.EnumerateFiles(backupDirectory, "*.json"))
            if (File.GetLastWriteTimeUtc(old) < now.UtcDateTime.AddDays(-15)) File.Delete(old);

        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data));
        File.Move(temp, _path, true);
    }
}

public sealed class TicketData
{
    public int LastId { get; set; }
    public Dictionary<long, DateTimeOffset> LastCreatedAt { get; set; } = [];
    public List<Ticket> Tickets { get; set; } = [];
}

public sealed class Ticket
{
    public int Id { get; set; }
    public long UserId { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public List<TicketMessage> Messages { get; set; } = [];
}

public sealed class TicketMessage
{
    public bool FromAdmin { get; set; }
    public string Text { get; set; } = "";
    public DateTimeOffset SentAt { get; set; }
}

public sealed record TicketResult(Ticket? Ticket, bool Created, TimeSpan RetryAfter);
