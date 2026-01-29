using GameServerApi.Services;
using Microsoft.AspNetCore.SignalR;

namespace GameServerApi.Hubs;

public class ChatHub : Hub
{
    private readonly IUserTrackerService _userTracker;

    public ChatHub(IUserTrackerService userTracker)
    {
        _userTracker = userTracker;
    }

    public override async Task OnConnectedAsync()
    {
        // incrémenter le compteur
        int count = await _userTracker.UserConnectedAsync();

        // notifier tous les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // décrémenter compteur
        int count = await _userTracker.UserDisconnectedAsync();

        // notifier tous les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnDisconnectedAsync(exception);
    }

    public async Task SendMessage(string user, string message)
    {
        await Clients.All.SendAsync("ReceiveMessage", user, message);
    }
}