using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Hubs;
using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using System.Net.Http;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GameServerApi.Services
{
    public class InventoryService
    {
        private readonly UserContext _userDb;
        private readonly ItemContext _itemDb;
        private readonly InventoryContext _inventoryDb;
        private readonly ProgressionContext _progressionDb;
        private readonly HttpClient _httpClient;
        private readonly ILogger<InventoryService> _logger;
        private readonly IHubContext<ChatHub> _hubContext;

        public InventoryService(
            UserContext userContext,
            ItemContext itemContext,
            InventoryContext inventoryContext,
            ProgressionContext progressionContext,
            ILogger<InventoryService> logger,
            IHubContext<ChatHub> hubContext)
        {
            _userDb = userContext;
            _itemDb = itemContext;
            _inventoryDb = inventoryContext;
            _progressionDb = progressionContext;
            _logger = logger;
            _httpClient = new HttpClient();
            _hubContext = hubContext;
        }

        private class ItemDto
        {
            public int id { get; set; }
            public string name { get; set; } = "";
            public int price { get; set; }
            public int maxQuantity { get; set; }
            public int clickValue { get; set; }
        }

        public async Task<bool> SeedAsync()
        {
            _logger.LogInformation("SeedAsync appelé : suppression de l'inventaire et des items actuels.");

            _inventoryDb.Inventories.RemoveRange(_inventoryDb.Inventories);
            await _inventoryDb.SaveChangesAsync();

            var allProgressions = await _progressionDb.Progressions.ToListAsync();
            foreach (var progression in allProgressions)
            {
                progression.TotalClickValue = 0;
            }
            await _progressionDb.SaveChangesAsync();
            _logger.LogInformation("TotalClickValue remis à 0 pour {Count} utilisateurs.", allProgressions.Count);

            _itemDb.Items.RemoveRange(_itemDb.Items);
            await _itemDb.SaveChangesAsync();

            _logger.LogInformation("Téléchargement des items distants…");

            var response = await _httpClient.GetAsync("https://csharp.nouvet.fr/front10/items.json");
            var json = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var remoteItems = JsonSerializer.Deserialize<List<ItemDto>>(json, options);

            if (remoteItems == null || remoteItems.Count == 0){
                _logger.LogError("Échec du seed : impossible de parser les items distants.");
                throw new GameException("Failed to parse remote items", "SEED_FAILED");
            }

            var items = remoteItems
                .Select(i => new Item(i.id, i.name, i.price, i.maxQuantity, i.clickValue))
                .ToList();

            await _itemDb.Items.AddRangeAsync(items);
            await _itemDb.SaveChangesAsync();

            _logger.LogInformation("Seed terminé : {Count} items insérés.", items.Count);

            return true;
        }

        public async Task<List<Item>> GetItemsAsync()
        {
            _logger.LogInformation("GetItemsAsync appelé.");

            var items = await _itemDb.Items.ToListAsync();
            if (items == null || items.Count == 0){
                _logger.LogWarning("Aucun item trouvé dans la base.");
                throw new GameException("No items found", "NO_ITEMS", 404);
            }
                
            return items;
        }

        public async Task<List<InventoryEntry>> GetUserInventoryAsync(int userId)
        {
            _logger.LogInformation("Récupération de l'inventaire pour UserId={UserId}", userId);

            var inventory = await _inventoryDb.Inventories
                .Where(i => i.UserId == userId)
                .ToListAsync();

            _logger.LogInformation("Inventaire récupéré : {Count} items.", inventory.Count);

            return inventory;
        }

        public async Task<List<InventoryEntry>> BuyItemAsync(int userId, int itemId)
        {
            _logger.LogInformation("BuyItemAsync : UserId={UserId}, ItemId={ItemId}", userId, itemId);

            var user = await _userDb.Users.FindAsync(userId);
            if (user == null){
                _logger.LogWarning("Achat interrompu : utilisateur introuvable.");
                throw new GameException("User not found", "USER_NOT_FOUND", 404);
            }    

            var item = await _itemDb.Items.FindAsync(itemId);
            if (item == null){
                _logger.LogWarning("Achat interrompu : item introuvable.");
                throw new GameException("Item not found", "ITEM_NOT_FOUND", 404);
            }
                
            var entry = await _inventoryDb.Inventories
                .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

            var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == userId);
            if (prog == null)
            {
                _logger.LogWarning("Achat interrompu : progression introuvable.");
                throw new GameException("No progression found", "NO_PROGRESSION", 404);
            }

            if (prog.Count < item.Price)
            {
                _logger.LogWarning("UserId={UserId} : pas assez de clicks pour acheter ItemId={ItemId}.", userId, itemId);
                throw new GameException("Not enough money", "NOT_ENOUGH_MONEY", 400);
            }

            if (entry != null && entry.Quantity >= item.MaxQuantity)
            {
                _logger.LogWarning("Inventaire plein pour UserId={UserId}, ItemId={ItemId}.", userId, itemId);
                throw new GameException("Inventory full", "INVENTORY_FULL", 400);
            }
            if (entry == null)
            {
                _logger.LogInformation("Création d'une nouvelle entrée dans l'inventaire.");
                var newEntry = new InventoryEntry(0, userId, itemId, 1);
                await _inventoryDb.Inventories.AddAsync(newEntry);
            }
            else
            {
                _logger.LogInformation("Augmentation de la quantité pour ItemId={ItemId}", itemId);
                var updatedEntry = new InventoryEntry(entry.Id, entry.UserId, entry.ItemId, entry.Quantity + 1);
                _inventoryDb.Entry(entry).State = EntityState.Detached;
                _inventoryDb.Inventories.Update(updatedEntry);
            }

            await _inventoryDb.SaveChangesAsync();

            try
            {
                _logger.LogInformation("Mise à jour de TotalClickValue pour UserId={UserId}", userId);
                var userInventory = await _inventoryDb.Inventories
                    .Where(i => i.UserId == userId)
                    .ToListAsync();

                var itemIds = userInventory.Select(i => i.ItemId).Distinct().ToList();
                var itemMap = await _itemDb.Items
                    .Where(it => itemIds.Contains(it.Id))
                    .ToDictionaryAsync(it => it.Id, it => it.ClickValue);

                var totalClickValue = 0;
                foreach (var inv in userInventory)
                {
                    if (itemMap.TryGetValue(inv.ItemId, out var cv))
                        totalClickValue += cv * inv.Quantity;
                }

                var progression = await _progressionDb.Progressions
                    .FirstOrDefaultAsync(p => p.UserId == userId);
                if (progression != null)
                {
                    progression.TotalClickValue = totalClickValue;
                    progression.Count -= item.Price;
                    
                    // Empêcher les valeurs négatives
                    if (progression.Count < 0)
                    {
                        progression.Count = 0;
                    }
                    
                    await _progressionDb.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la mise à jour de la progression.");
            }

            var userInventoryResult = await _inventoryDb.Inventories
                .Where(i => i.UserId == userId)
                .ToListAsync();

            if (item.Price > 10000)
            {
                _logger.LogInformation("UserId={UserId} a acheté un item épique : {ItemName} (prix: {Price})", userId, item.Name, item.Price);
                var systemMessage = $"SYSTEM: {user.Username} vient d'acquérir {item.Name} !";
                await _hubContext.Clients.All.SendAsync("ReceiveMessage", "SYSTEM", systemMessage);
            }

            return userInventoryResult;
        }
    }
}