using System.Collections.Concurrent;

namespace GameServerApi.Services;

public interface IUserTrackerService
{
    Task<int> UserConnectedAsync();
    Task<int> UserDisconnectedAsync();
    int GetOnlineUsers();
    Task RegisterUserAsync(string connectionId, int userId);
    Task UnregisterUserAsync(string connectionId);
    List<int> GetConnectedUserIds();
    string? GetConnectionIdByUserId(int userId);
}

public class UserTrackerService : IUserTrackerService
{
    private int _onlineUsers = 0;
    private readonly ConcurrentDictionary<string, int> _connectionToUser = new();
    private readonly ConcurrentDictionary<int, string> _userToConnection = new();

    public Task<int> UserConnectedAsync()
    {
        // Incrémentation atomique (thread-safe)
        Interlocked.Increment(ref _onlineUsers);
        return Task.FromResult(_onlineUsers);
    }

    public Task<int> UserDisconnectedAsync()
    {
        // Décrémentation atomique, on évite le négatif par sécurité
        if (_onlineUsers > 0)
        {
            Interlocked.Decrement(ref _onlineUsers);
        }
        return Task.FromResult(_onlineUsers);
    }

    public int GetOnlineUsers() => _onlineUsers;

    public Task RegisterUserAsync(string connectionId, int userId)
    {
        _connectionToUser[connectionId] = userId;
        _userToConnection[userId] = connectionId;
        return Task.CompletedTask;
    }

    public Task UnregisterUserAsync(string connectionId)
    {
        if (_connectionToUser.TryRemove(connectionId, out var userId))
        {
            _userToConnection.TryRemove(userId, out _);
        }
        return Task.CompletedTask;
    }

    public List<int> GetConnectedUserIds()
    {
        return _connectionToUser.Values.Distinct().ToList();
    }

    public string? GetConnectionIdByUserId(int userId)
    {
        _userToConnection.TryGetValue(userId, out var connectionId);
        return connectionId;
    }
}