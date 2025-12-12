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
            try
            {
                _inventoryDb.Inventories.RemoveRange(_inventoryDb.Inventories);
                await _inventoryDb.SaveChangesAsync();

                _itemDb.Items.RemoveRange(_itemDb.Items);
                await _itemDb.SaveChangesAsync();

                var response = await _httpClient.GetAsync("https://csharp.nouvet.fr/front4/items.json");
                var json = await response.Content.ReadAsStringAsync();

                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var remoteItems = JsonSerializer.Deserialize<List<ItemDto>>(json, options);
                if (remoteItems == null || remoteItems.Count == 0)
                    throw new InvalidOperationException("SEED_FAILED: Failed to parse remote items");

                var items = remoteItems
                    .Select(i => new Item(i.id, i.name, i.price, i.maxQuantity, i.clickValue))
                    .ToList();

                await _itemDb.Items.AddRangeAsync(items);
                await _itemDb.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                throw new Exception("SEED_FAILED: " + ex.Message);
            }
        }

        public async Task<List<Item>> GetItemsAsync()
        {
            var items = await _itemDb.Items.ToListAsync();
            if (items == null || items.Count == 0)
                throw new InvalidOperationException("NO_ITEMS");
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
            if (user == null) throw new InvalidOperationException("USER_NOT_FOUND");

            var item = await _itemDb.Items.FindAsync(itemId);
            if (item == null) throw new InvalidOperationException("ITEM_NOT_FOUND");

            var entry = await _inventoryDb.Inventories
                .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

            var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == userId);
            if (prog == null) throw new InvalidOperationException("NO_PROGRESSION");

            if (prog.Count < item.Price) throw new InvalidOperationException("NOT_ENOUGH_MONEY");

            if (entry != null && entry.Quantity >= item.MaxQuantity) throw new InvalidOperationException("INVENTORY_FULL");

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

            try
            {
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
                    await _progressionDb.SaveChangesAsync();
                }
            }
            catch
            {
                // ignore progression update errors
            }

            var userInventoryResult = await _inventoryDb.Inventories
                .Where(i => i.UserId == userId)
                .ToListAsync();

            return userInventoryResult;
        }
    }
}