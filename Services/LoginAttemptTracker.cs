using System.Collections.Concurrent;

namespace Portfolio.Services;

/// <summary>Counts failed logins and locks the account for a while after too many failures.</summary>
public class LoginAttemptTracker
{
    private sealed class Entry
    {
        public int Fails;
        public DateTime? LockedUntil;
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    public bool IsLocked(string key, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_entries.TryGetValue(key, out var e)) return false;
        lock (e)
        {
            if (e.LockedUntil is DateTime until)
            {
                if (until > DateTime.UtcNow)
                {
                    remaining = until - DateTime.UtcNow;
                    return true;
                }
                e.LockedUntil = null;
                e.Fails = 0;
            }
        }
        return false;
    }

    public void Fail(string key, int maxAttempts, TimeSpan lockFor)
    {
        if (_entries.Count > 1000) Prune();
        var e = _entries.GetOrAdd(key, _ => new Entry());
        lock (e)
        {
            e.Fails++;
            if (e.Fails >= maxAttempts) e.LockedUntil = DateTime.UtcNow.Add(lockFor);
        }
    }

    public void Success(string key) => _entries.TryRemove(key, out _);

    private void Prune()
    {
        foreach (var kv in _entries)
        {
            if (kv.Value.LockedUntil is null || kv.Value.LockedUntil < DateTime.UtcNow)
                _entries.TryRemove(kv.Key, out _);
        }
    }
}