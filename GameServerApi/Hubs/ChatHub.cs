using GameServerApi.Services;
using Microsoft.AspNetCore.SignalR;

namespace GameServerApi.Hubs;

public class ChatHub : Hub
{
    private readonly IUserTrackerService _userTracker;
    private readonly ILogger<ChatHub> _logger;

    // Injection du service Singleton défini dans Program.cs
    public ChatHub(IUserTrackerService userTracker, ILogger<ChatHub> logger)
    {
        _userTracker = userTracker;
        _logger = logger;
    }

    // Appelé automatiquement à chaque connexion WebSocket
    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Nouvelle connexion WebSocket: ConnectionId={ConnectionId}", Context.ConnectionId);

        // 1. Incrémenter le compteur
        int count = await _userTracker.UserConnectedAsync();

        // 2. Notifier TOUS les clients du nouveau total
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnConnectedAsync();
    }

    // Appelé automatiquement à chaque déconnexion
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("Déconnexion WebSocket: ConnectionId={ConnectionId}", Context.ConnectionId);

        // 1. Retirer l'association userId <-> connectionId
        await _userTracker.UnregisterUserAsync(Context.ConnectionId);

        // 2. Décrémenter le compteur
        int count = await _userTracker.UserDisconnectedAsync();

        // 3. Notifier TOUS les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnDisconnectedAsync(exception);
    }

    // Méthode appelée par le client pour s'identifier
    public async Task Login(int userId)
    {
        _logger.LogInformation("Login appelé: UserId={UserId}, ConnectionId={ConnectionId}", userId, Context.ConnectionId);

        // Associer le connectionId à l'userId
        await _userTracker.RegisterUserAsync(Context.ConnectionId, userId);

        _logger.LogInformation("Joueur enregistré: UserId={UserId} est maintenant associé à ConnectionId={ConnectionId}", userId, Context.ConnectionId);
    }

    // Ta méthode existante pour le chat
    public async Task SendMessage(string user, string message)
    {
        await Clients.All.SendAsync("ReceiveMessage", user, message);
    }
}