using GameServerApi.Services;
using Microsoft.AspNetCore.SignalR;

namespace GameServerApi.Hubs;

public class ChatHub : Hub
{
    private readonly IUserTrackerService _userTracker;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(IUserTrackerService userTracker, ILogger<ChatHub> logger)
    {
        _userTracker = userTracker;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("Nouvelle connexion WebSocket: ConnectionId={ConnectionId}", Context.ConnectionId);

        // incrémenter le compteur
        int count = await _userTracker.UserConnectedAsync();

        // notifier tous les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("D�connexion WebSocket: ConnectionId={ConnectionId}", Context.ConnectionId);

        await _userTracker.UnregisterUserAsync(Context.ConnectionId);

        // décrémenter compteur
        int count = await _userTracker.UserDisconnectedAsync();

        // notifier tous les clients
        await Clients.All.SendAsync("UpdateUserCount", count);

        await base.OnDisconnectedAsync(exception);
    }

    // Methode appelee par le client pour s'identifier
    public async Task Login(int userId)
    {
        _logger.LogInformation("Login appel�: UserId={UserId}, ConnectionId={ConnectionId}", userId, Context.ConnectionId);

        // Associer le connectionId à l'userId
        await _userTracker.RegisterUserAsync(Context.ConnectionId, userId);

        _logger.LogInformation("Joueur enregistr�: UserId={UserId} est maintenant associ� � ConnectionId={ConnectionId}", userId, Context.ConnectionId);
    }

    // Ta m�thode existante pour le chat
    public async Task SendMessage(string user, string message)
    {
        await Clients.All.SendAsync("ReceiveMessage", user, message);
    }
}