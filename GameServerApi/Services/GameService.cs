using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;

namespace GameServerApi.Services
{
    public class GameService
    {
        private readonly ProgressionContext _progressionDb;
        private readonly InventoryContext _inventoryDb;
        private readonly ItemContext _itemDb;
        private readonly ILogger<GameService> _logger;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly IUserTrackerService _userTracker;

        public GameService(
    ProgressionContext progressionDb,
    InventoryContext inventoryDb,
    ItemContext itemDb,
    ILogger<GameService> logger,
    IHubContext<ChatHub> hubContext,
    IUserTrackerService userTracker)
{
    _progressionDb = progressionDb;
    _inventoryDb = inventoryDb;
    _itemDb = itemDb;
    _logger = logger;
    _hubContext = hubContext;
    _userTracker = userTracker;
}

    //click 
        public async Task<ClickResponse> ClickAsync(int userId)
        {
            _logger.LogInformation("ClickAsync appelé pour UserId={UserId}", userId);
            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null)
            {
                _logger.LogWarning("Progression introuvable pour UserId={UserId}", userId);
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 400);
            }

            int itemBonus = progression.TotalClickValue;
            
            // Calcul sécurisé de l'increment pour éviter l'overflow
            long incrementLong = (long)progression.Multiplier * itemBonus + progression.Multiplier;
            int increment;
            
            if (incrementLong > int.MaxValue)
            {
                increment = int.MaxValue;
            }
            else if (incrementLong < int.MinValue)
            {
                increment = int.MinValue;
            }
            else
            {
                increment = (int)incrementLong;
            }

            _logger.LogDebug(
            "Click: Multiplier={Multiplier}, ItemBonus={ItemBonus}, Increment={Increment}",
            progression.Multiplier, itemBonus, increment);

            // Appliquer l'increment en évitant overflow et underflow
            if (increment > 0)
            {
                // Ajout positif : vérifier l'overflow
                if (progression.Count <= int.MaxValue - increment)
                {
                    progression.Count += increment;
                }
                else
                {
                    progression.Count = int.MaxValue;
                }
            }
            else if (increment < 0)
            {
                // Ajout négatif (soustraction) : vérifier qu'on ne passe pas en négatif
                if (progression.Count >= -increment)
                {
                    progression.Count += increment;
                }
                else
                {
                    progression.Count = 0;
                }
            }
            
            // Sécurité finale pour garantir qu'on ne passe jamais en négatif
            if (progression.Count < 0)
            {
                progression.Count = 0;
            }
            
            int oldBestScore = progression.BestScore;
            progression.BestScore = Math.Max(progression.BestScore, progression.Count);

            await _progressionDb.SaveChangesAsync();

            // Envoyer un événement BestScoreUpdate si le record a été battu
            if (progression.BestScore > oldBestScore)
            {
                var connectionId = _userTracker.GetConnectionIdByUserId(userId);
                if (connectionId != null)
                {
                    _logger.LogInformation("Nouveau record pour UserId={UserId}: {BestScore}", userId, progression.BestScore);
                    await _hubContext.Clients.Client(connectionId).SendAsync("BestScoreUpdate", progression.BestScore);
                }
            }

            return new ClickResponse
            {
                Count = progression.Count,
                Multiplier = progression.Multiplier
            };
        }

        // Récupérer la progression
        public async Task<Progression> GetProgressionAsync(int userId)
        {
            _logger.LogInformation("GetProgressionAsync appelé pour UserId={UserId}", userId);
            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null)
            {
                _logger.LogWarning("Progression introuvable pour UserId={UserId}", userId);
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);
            }
            _logger.LogDebug(
        "Progression récupérée : Count={Count}, Multiplier={Multiplier}, BestScore={BestScore}, TotalClickValue={TotalClickValue}",
        progression.Count, progression.Multiplier, progression.BestScore, progression.TotalClickValue);
            return progression;
        }

        // Initialiser une nouvelle progression
        public async Task<Progression> InitializeAsync(int userId)
        {
            _logger.LogInformation("InitializeAsync appelé pour UserId={UserId}", userId);

            var existingProgression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (existingProgression != null){
                 _logger.LogWarning("Impossible d'initialiser : progression déjà existante pour UserId={UserId}", userId);
                 throw new GameException("Progression déjà existante", "PROGRESSION_EXISTS", 400);
            }
                

            var newProgression = new Progression
            {
                UserId = userId,
                Count = 0,
                Multiplier = 1,
                BestScore = 0,
                TotalClickValue = 0
            };

            _progressionDb.Progressions.Add(newProgression);
            await _progressionDb.SaveChangesAsync();

            _logger.LogInformation(
            "Nouvelle progression créée pour UserId={UserId} (Count={Count}, Multiplier={Multiplier}, BestScore={BestScore}, TotalClickValue={TotalClickValue})",
            newProgression.UserId, newProgression.Count, newProgression.Multiplier, newProgression.BestScore, newProgression.TotalClickValue);

            return newProgression;
        }

        // Reset de la progression
        public async Task<Progression> ResetAsync(int userId)
        {
            _logger.LogInformation("ResetAsync appelé pour UserId={UserId}", userId);

            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null){
                _logger.LogWarning("Reset impossible : progression introuvable pour UserId={UserId}", userId);
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);
            }

            int cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
            _logger.LogDebug("Coût du reset pour UserId={UserId} : {Cost} (Count actuel = {Count})", userId, cost, progression.Count);
            if (progression.Count < cost){
                _logger.LogWarning(
                "Reset refusé pour UserId={UserId} : Count={Count} < Cost={Cost}",
                userId, progression.Count, cost);
                throw new GameException("Pas assez de clicks pour reset", "INSUFFICIENT_CLICKS", 400);
            }

            // Supprimer inventaire
            var inventories = await _inventoryDb.Inventories
                .Where(i => i.UserId == userId)
                .ToListAsync();

            if (inventories.Count > 0)
            {
                _logger.LogInformation("Suppression de {Count} objets d'inventaire pour UserId={UserId}", inventories.Count, userId);
                _inventoryDb.Inventories.RemoveRange(inventories);
                await _inventoryDb.SaveChangesAsync();
            }
            else{
                _logger.LogDebug("Aucun objet d'inventaire à supprimer pour UserId={UserId}", userId);
            }

            int oldMultiplier = progression.Multiplier;
            int oldScore = progression.Count;

            progression.Count = 0;
            progression.Multiplier += 1;
            progression.TotalClickValue = 0;

            await _progressionDb.SaveChangesAsync();


            _logger.LogInformation(
                "Reset réussi pour UserId={UserId} : nouveau Multiplier={NewMultiplier} (ancien={OldMultiplier}), TotalClickValue remis à 0",
                userId,
                progression.Multiplier,
                oldMultiplier
            );
            return progression;
        }

        // Calcul du coût du reset
        public async Task<int> GetResetCostAsync(int userId)
        {

            _logger.LogInformation("GetResetCostAsync appelé pour UserId={UserId}", userId);

            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null){
                _logger.LogWarning("Aucune progression trouvée pour UserId={UserId}", userId);
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);
            }

            int cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));

            _logger.LogDebug(
            "Coût du reset calculé pour UserId={UserId} : Multiplier={Multiplier}, Cost={Cost}",
            userId, progression.Multiplier, cost);

            return cost;
        }

        // Récupérer le meilleur score
        public async Task<BestScoreResponse> GetBestScoreAsync()
        {
            _logger.LogInformation("GetBestScoreAsync appelé pour récupérer le meilleur score global.");

            var bestProgression = await _progressionDb.Progressions
                .OrderByDescending(p => p.BestScore)
                .FirstOrDefaultAsync();

            if (bestProgression == null){
                _logger.LogWarning("Aucune progression trouvée lors de la récupération du meilleur score.");
                throw new GameException("Aucune progression trouvée", "NO_PROGRESSIONS", 404);
            }

            _logger.LogInformation(
                "Meilleur score trouvé : UserId={UserId}, BestScore={BestScore}",
                bestProgression.UserId,
                bestProgression.BestScore
            );

            return new BestScoreResponse
            {
                UserId = bestProgression.UserId,
                BestScore = bestProgression.BestScore
            };
        }

        public class ClickResponse
        {
            public int Count { get; set; }
            public int Multiplier { get; set; }
        }

        public class BestScoreResponse
        {
            public int UserId { get; set; }
            public int BestScore { get; set; }
        }
    }
}
