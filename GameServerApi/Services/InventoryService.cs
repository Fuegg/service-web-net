using GameServerApi.Exceptions;
using GameServerApi.Models;
using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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

        public InventoryService(
            UserContext userContext,
            ItemContext itemContext,
            InventoryContext inventoryContext,
            ProgressionContext progressionContext)
        {
            _userDb = userContext;
            _itemDb = itemContext;
            _inventoryDb = inventoryContext;
            _progressionDb = progressionContext;
            _httpClient = new HttpClient();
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
            _inventoryDb.Inventories.RemoveRange(_inventoryDb.Inventories);
            _itemDb.Items.RemoveRange(_itemDb.Items);

            var progressions = await _progressionDb.Progressions.ToListAsync();
            foreach (var progression in progressions)
            {
                progression.TotalClickValue = 0;
            }
            _progressionDb.UpdateRange(progressions);

            await _inventoryDb.SaveChangesAsync();
            await _itemDb.SaveChangesAsync();
            await _progressionDb.SaveChangesAsync();

            var response = await _httpClient.GetAsync("https://csharp.nouvet.fr/front4/items.json");
            var json = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var remoteItems = JsonSerializer.Deserialize<List<ItemDto>>(json, options);
            if (remoteItems == null || remoteItems.Count == 0)
                throw new GameException("Failed to parse remote items", "SEED_FAILED");

            var items = remoteItems
                .Select(i => new Item(i.id, i.name, i.price, i.maxQuantity, i.clickValue))
                .ToList();

            await _itemDb.Items.AddRangeAsync(items);
            await _itemDb.SaveChangesAsync();

            return true;
        }

        public async Task<List<Item>> GetItemsAsync()
        {
            var items = await _itemDb.Items.ToListAsync();
            if (items == null || items.Count == 0)
                throw new GameException("No items found", "NO_ITEMS", 404);
            return items;
        }

        public async Task<List<InventoryEntry>> GetUserInventoryAsync(int userId)
        {
            var inventory = await _inventoryDb.Inventories
                .Where(i => i.UserId == userId)
                .ToListAsync();

            return inventory;
        }

        public async Task<List<InventoryEntry>> BuyItemAsync(int userId, int itemId)
        {
            var user = await _userDb.Users.FindAsync(userId);
            if (user == null)
                throw new GameException("User not found", "USER_NOT_FOUND", 404);

            var item = await _itemDb.Items.FindAsync(itemId);
            if (item == null)
                throw new GameException("Item not found", "ITEM_NOT_FOUND", 404);

            // Utiliser une transaction pour garantir l'atomicité
            await using var transaction = await _progressionDb.Database.BeginTransactionAsync();
            
            try
            {
                var entry = await _inventoryDb.Inventories
                    .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

                var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == userId);
                if (prog == null)
                    throw new GameException("No progression found", "NO_PROGRESSION", 404);

                if (prog.Count < item.Price)
                    throw new GameException(
                        $"Not enough money! Need {item.Price:N0}, have {prog.Count:N0}", 
                        "NOT_ENOUGH_MONEY", 
                        400);

                if (entry != null && entry.Quantity >= item.MaxQuantity)
                    throw new GameException("Inventory full for this item", "INVENTORY_FULL", 400);

                // 1. Ajouter l'item à l'inventaire
                if (entry == null)
                {
                    var newEntry = new InventoryEntry(0, userId, itemId, 1);
                    await _inventoryDb.Inventories.AddAsync(newEntry);
                }
                else
                {
                    var updatedEntry = new InventoryEntry(entry.Id, entry.UserId, entry.ItemId, entry.Quantity + 1);
                    _inventoryDb.Entry(entry).State = EntityState.Detached;
                    _inventoryDb.Inventories.Update(updatedEntry);
                }

                await _inventoryDb.SaveChangesAsync();

                // 2. Calculer le nouveau TotalClickValue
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

                // 3. Débiter l'argent et mettre à jour TotalClickValue
                prog.TotalClickValue = totalClickValue;
                prog.Count -= item.Price;
                await _progressionDb.SaveChangesAsync();

                // 4. Tout s'est bien passé, on valide la transaction
                await transaction.CommitAsync();

                // 5. Retourner l'inventaire mis à jour
                var userInventoryResult = await _inventoryDb.Inventories
                    .Where(i => i.UserId == userId)
                    .ToListAsync();

                return userInventoryResult;
            }
            catch
            {
                // En cas d'erreur, annuler toutes les modifications
                await transaction.RollbackAsync();
                throw;
            }
        }
    }
}