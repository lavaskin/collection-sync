namespace CollectionSync;

public readonly record struct ActivityEntry(DateTime Timestamp, string Category, string Message, bool IsWarning = false);

public sealed class ActivityLog
{
    private const int MaxEntries = 300;
    private readonly object _lock = new();
    private readonly List<ActivityEntry> _entries = [];

    public void Add(string category, string message, bool isWarning = false)
    {
        lock (_lock)
        {
            _entries.Add(new ActivityEntry(DateTime.Now, category, message, isWarning));
            if (_entries.Count > MaxEntries)
                _entries.RemoveRange(0, _entries.Count - MaxEntries);
        }
    }

    public List<ActivityEntry> Snapshot()
    {
        lock (_lock)
        {
            return [.. _entries];
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
        }
    }
}
