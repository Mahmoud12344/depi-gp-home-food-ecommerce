using depiR5gp.Services.Interfaces;

namespace depiR5gp.Services.Implementations;

/// In-memory presence. Correct for a single app instance only (see Azure notes).
public class PresenceTracker : IPresenceTracker
{
    private readonly Dictionary<int, HashSet<string>> _connections = new();
    private readonly object _lock = new();

    public void UserConnected(int userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set))
            {
                set = new HashSet<string>();
                _connections[userId] = set;
            }
            set.Add(connectionId);
        }
    }

    public void UserDisconnected(int userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var set)) return;
            set.Remove(connectionId);
            if (set.Count == 0) _connections.Remove(userId);
        }
    }

    public bool IsOnline(int userId)
    {
        lock (_lock) return _connections.ContainsKey(userId);
    }
}