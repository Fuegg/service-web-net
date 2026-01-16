using GameServerApi.Services;
using Microsoft.AspNetCore.SignalR;

namespace GameServerApi.Hubs;

public class ChatHub : Hub
{
    private readonly IUserTrackerService _userTracker;

    // Injection du service Singleton défini dans Program.cs
    public ChatHub(IUserTrackerService userTracker)
    {
        _userTracker = userTracker;
    }

    // Appelé automatiquement à chaque connexion WebSocket
    public override async Task OnConnectedAsync()
    {
        // 1. Incrémenter le compteur
        int count = await _userTracker.UserConnectedAsync();

        // 2. Notifier TOUS les clients du nouveau total
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnConnectedAsync();
    }

    // Appelé automatiquement à chaque déconnexion
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // 1. Décrémenter le compteur
        int count = await _userTracker.UserDisconnectedAsync();

        // 2. Notifier TOUS les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnDisconnectedAsync(exception);
    }

    // Ta méthode existante pour le chat
    public async Task SendMessage(string user, string message)
    {
        await Clients.All.SendAsync("ReceiveMessage", user, message);
    }
}