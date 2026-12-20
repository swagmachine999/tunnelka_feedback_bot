namespace TunnelkaFeedbackBot;

public sealed class BotErrorLog
{
    private readonly string _directory;
    private readonly object _gate = new();

    public BotErrorLog(string directory)
    {
        _directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(_directory);
        DeleteExpired();
    }

    public void Record(Exception exception)
    {
        lock (_gate)
        {
            var path = Path.Combine(_directory, DateTime.UtcNow.ToString("yyyy-MM-dd") + ".log");
            File.AppendAllText(path, $"[{DateTime.UtcNow:O}] {exception}\n");
            DeleteExpired();
        }
    }

    private void DeleteExpired()
    {
        foreach (var path in Directory.EnumerateFiles(_directory, "*.log"))
            if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-15)) File.Delete(path);
    }
}
