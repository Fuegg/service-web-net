using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using GameServerApi.Models;
using GameServerApi.Hubs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GameServerApi.Services
{
    public class PassiveIncomeService : BackgroundService
    {
        private readonly ILogger<PassiveIncomeService> _logger;
        private readonly IServiceProvider _serviceProvider;

        public PassiveIncomeService(ILogger<PassiveIncomeService> logger, IServiceProvider serviceProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("PassiveIncomeService démarré.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<ProgressionContext>();
                        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<ChatHub>>();
                        var userTracker = scope.ServiceProvider.GetRequiredService<IUserTrackerService>();

                        var allProgressions = await db.Progressions.ToListAsync(stoppingToken);

                        // Récupérer la liste des userId connectés
                        var connectedUserIds = userTracker.GetConnectedUserIds();

                        foreach (var progression in allProgressions)
                        {
                            int oldCount = progression.Count;
                            int oldBestScore = progression.BestScore;

                            if (progression.Count < int.MaxValue)
                            {
                                progression.Count += 1;
                            }

                            // Mettre à jour le BestScore si nécessaire
                            progression.BestScore = Math.Max(progression.BestScore, progression.Count);

                            // Envoyer l'événement ScoreUpdate uniquement si le joueur est connecté
                            if (connectedUserIds.Contains(progression.UserId))
                            {
                                var connectionId = userTracker.GetConnectionIdByUserId(progression.UserId);
                                if (connectionId != null)
                                {
                                    _logger.LogDebug("Envoi ScoreUpdate à UserId={UserId}, ConnectionId={ConnectionId}, Score={Score}", 
                                        progression.UserId, connectionId, progression.Count);
                                    await hubContext.Clients.Client(connectionId).SendAsync("ScoreUpdate", progression.Count, stoppingToken);

                                    // Envoyer BestScoreUpdate si le record a été battu
                                    if (progression.BestScore > oldBestScore)
                                    {
                                        _logger.LogInformation("Nouveau record via revenu passif pour UserId={UserId}: {BestScore}", 
                                            progression.UserId, progression.BestScore);
                                        await hubContext.Clients.Client(connectionId).SendAsync("BestScoreUpdate", progression.BestScore, stoppingToken);
                                    }
                                }
                                else
                                {
                                    _logger.LogWarning("ConnectionId null pour UserId={UserId}", progression.UserId);
                                }
                            }
                        }

                        await db.SaveChangesAsync(stoppingToken);

                        _logger.LogInformation("Revenu passif distribué à {Count} utilisateurs. Events envoyés à {ConnectedCount} joueurs connectés.", 
                            allProgressions.Count, connectedUserIds.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erreur lors de la distribution du revenu passif.");
                }

                // Attendre 30 secondes avant le prochain tick
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }

            _logger.LogInformation("PassiveIncomeService arrêté.");
        }
    }
}

