namespace GameServerApi.Services;

public interface IUserTrackerService
{
    Task<int> UserConnectedAsync();
    Task<int> UserDisconnectedAsync();
    int GetOnlineUsers();
}

public class UserTrackerService : IUserTrackerService
{
    private int _onlineUsers = 0;

    public Task<int> UserConnectedAsync()
    {
        Interlocked.Increment(ref _onlineUsers);
        return Task.FromResult(_onlineUsers);
    }

    public Task<int> UserDisconnectedAsync()
    {
        if (_onlineUsers > 0)
        {
            Interlocked.Decrement(ref _onlineUsers);
        }
        return Task.FromResult(_onlineUsers);
    }

    public int GetOnlineUsers() => _onlineUsers;
}