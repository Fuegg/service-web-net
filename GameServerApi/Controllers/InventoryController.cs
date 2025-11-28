using GameServerApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class InventoryController : ControllerBase
{
    private readonly UserContext _userDb;
    private readonly ItemContext _itemDb;
    private readonly InventoryContext _inventoryDb;
    private readonly HttpClient _httpClient;

    public InventoryController(
        UserContext userContext,
        ItemContext itemContext,
        InventoryContext inventoryContext)
    {
        _userDb = userContext;
        _itemDb = itemContext;
        _inventoryDb = inventoryContext;
        _httpClient = new HttpClient();
    }

    // DTO pour items.json (champs en minuscules)
    private class ItemDto
    {
        public int id { get; set; }
        public string name { get; set; } = "";
        public int price { get; set; }
        public int maxQuantity { get; set; }
        public int clickValue { get; set; }
    }

    // GET: api/Inventory/Seed
    // Vide Items + Inventories puis insère les objets depuis items.json
    [HttpGet("Seed")]
    public async Task<ActionResult<bool>> Seed()
    {
        try
        {
            // Vider inventaires + items
            _inventoryDb.Inventories.RemoveRange(_inventoryDb.Inventories);
            await _inventoryDb.SaveChangesAsync();

            _itemDb.Items.RemoveRange(_itemDb.Items);
            await _itemDb.SaveChangesAsync();

            // Récupérer le JSON distant
            var response = await _httpClient.GetAsync("https://csharp.nouvet.fr/front4/items.json");
            if (!response.IsSuccessStatusCode) return BadRequest("SEED_FAILED");

            var json = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var remoteItems = JsonSerializer.Deserialize<List<ItemDto>>(json, options);
            if (remoteItems == null || remoteItems.Count == 0) return BadRequest("SEED_FAILED");

            // Mapper vers tes entités Item
            var items = remoteItems
                .Select(i => new Item(i.id, i.name, i.price, i.maxQuantity, i.clickValue))
                .ToList();

            await _itemDb.Items.AddRangeAsync(items);
            await _itemDb.SaveChangesAsync();

            return Ok(true);
        }
        catch
        {
            return BadRequest("SEED_FAILED");
        }
    }

    // GET: api/Inventory/Items
    // Liste tous les objets disponibles à l’achat
    [HttpGet("Items")]
    public async Task<ActionResult<IEnumerable<Item>>> GetItems()
    {
        var items = await _itemDb.Items.ToListAsync();
        if (items.Count == 0) return NotFound("NO_ITEMS");
        return Ok(items);
    }

    // GET: api/Inventory/UserInventory/{userId}
    // Liste tous les objets dans l’inventaire d’un utilisateur
    [HttpGet("UserInventory/{userId}")]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> GetUserInventory(int userId)
    {
        var inventory = await _inventoryDb.Inventories
            .Where(i => i.UserId == userId)
            .ToListAsync();

        // Si vide → juste []
        return Ok(inventory);
    }

    [HttpPost("Buy/{userId}/{itemId}")]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> BuyItem(int userId, int itemId)
    {
        var user = await _userDb.Users.FindAsync(userId);
        if (user == null) return BadRequest("USER_NOT_FOUND");

        var item = await _itemDb.Items.FindAsync(itemId);
        if (item == null) return BadRequest("ITEM_NOT_FOUND");

        var entry = await _inventoryDb.Inventories
            .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

        if (entry != null && entry.Quantity >= item.MaxQuantity)
            return BadRequest("INVENTORY_FULL");

        // Maj inventaire
        if (entry == null)
        {
            var newEntry = new InventoryEntry(0, userId, itemId, 1);
            await _inventoryDb.Inventories.AddAsync(newEntry);
        }
        else
        {
            // InventoryEntry est immuable (record) — éviter de créer une nouvelle instance
            // tout en laissant l'ancienne instance trackée, ce qui provoque un conflit.
            // Solution : détacher l'instance trackée puis attacher la nouvelle avec la quantité mise à jour.
            var updatedEntry = new InventoryEntry(entry.Id, entry.UserId, entry.ItemId, entry.Quantity + 1);

            // Détacher l'ancienne instance suivie par le DbContext
            _inventoryDb.Entry(entry).State = EntityState.Detached;

            // Attacher/mettre à jour la nouvelle instance
            _inventoryDb.Inventories.Update(updatedEntry);
        }

        // Sauvegardes
        await _inventoryDb.SaveChangesAsync();

        var userInventory = await _inventoryDb.Inventories
            .Where(i => i.UserId == userId)
            .ToListAsync();

        return Ok(userInventory);
    }

}
