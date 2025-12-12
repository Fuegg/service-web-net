using GameServerApi.Exceptions;
using GameServerApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameServerApi.Services
{
    public class GameService
    {
        private readonly ProgressionContext _progressionDb;
        private readonly InventoryContext _inventoryDb;
        private readonly ItemContext _itemDb;

        public GameService(
            ProgressionContext progressionDb,
            InventoryContext inventoryDb,
            ItemContext itemDb)
        {
            _progressionDb = progressionDb;
            _inventoryDb = inventoryDb;
            _itemDb = itemDb;
        }

        // Click
        public async Task<ClickResponse> ClickAsync(int userId)
        {
            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null)
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);

            int itemBonus = progression.TotalClickValue;
            int increment = progression.Multiplier * itemBonus + progression.Multiplier;

            progression.Count += increment;
            progression.BestScore = Math.Max(progression.BestScore, progression.Count);

            await _progressionDb.SaveChangesAsync();

            return new ClickResponse
            {
                Count = progression.Count,
                Multiplier = progression.Multiplier
            };
        }

        // Récupérer la progression
        public async Task<Progression> GetProgressionAsync(int userId)
        {
            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null)
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);

            return progression;
        }

        // Initialiser une nouvelle progression
        public async Task<Progression> InitializeAsync(int userId)
        {
            var existingProgression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (existingProgression != null)
                throw new GameException("Progression déjà existante", "PROGRESSION_EXISTS", 400);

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

            return newProgression;
        }

        // Reset de la progression
        public async Task<Progression> ResetAsync(int userId)
        {
            // Utiliser une transaction pour garantir l'atomicité
            await using var transaction = await _progressionDb.Database.BeginTransactionAsync();
            
            try
            {
                var progression = await _progressionDb.Progressions
                    .FirstOrDefaultAsync(p => p.UserId == userId);

                if (progression == null)
                    throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);

                int cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
                if (progression.Count < cost)
                    throw new GameException("Pas assez de clicks pour reset", "INSUFFICIENT_CLICKS", 400);

                // 1. Supprimer l'inventaire
                var inventories = await _inventoryDb.Inventories
                    .Where(i => i.UserId == userId)
                    .ToListAsync();

                if (inventories.Count > 0)
                {
                    _inventoryDb.Inventories.RemoveRange(inventories);
                    await _inventoryDb.SaveChangesAsync();
                }

                // 2. Réinitialiser la progression
                progression.Count = 0;
                progression.Multiplier += 1;
                progression.TotalClickValue = 0;

                await _progressionDb.SaveChangesAsync();

                // 3. Tout s'est bien passé, valider la transaction
                await transaction.CommitAsync();

                return progression;
            }
            catch
            {
                // En cas d'erreur, annuler toutes les modifications
                await transaction.RollbackAsync();
                throw;
            }
        }

        // Calcul du coût du reset
        public async Task<int> GetResetCostAsync(int userId)
        {
            var progression = await _progressionDb.Progressions
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (progression == null)
                throw new GameException("Progression introuvable", "NO_PROGRESSION", 404);

            return (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
        }

        // Récupérer le meilleur score
        public async Task<BestScoreResponse> GetBestScoreAsync()
        {
            var bestProgression = await _progressionDb.Progressions
                .OrderByDescending(p => p.BestScore)
                .FirstOrDefaultAsync();

            if (bestProgression == null)
                throw new GameException("Aucune progression trouvée", "NO_PROGRESSIONS", 404);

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
