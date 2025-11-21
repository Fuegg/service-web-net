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
    private readonly ProgressionContext _progressionDb;
    private readonly HttpClient _httpClient;

    public InventoryController(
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

    // POST: api/Inventory/Buy/{userId}/{itemId}
    // Achète un objet, met à jour l’inventaire et la progression, et renvoie l’inventaire
    [HttpPost("Buy/{userId}/{itemId}")]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> BuyItem(int userId, int itemId)
    {
        // Vérifier l’utilisateur
        var user = await _userDb.Users.FindAsync(userId);
        if (user == null) return BadRequest("USER_NOT_FOUND");

        // Récupérer l’item
        var item = await _itemDb.Items.FindAsync(itemId);
        if (item == null) return BadRequest("ITEM_NOT_FOUND");

        // Récupérer la progression
        var progression = await _progressionDb.Progressions
            .SingleOrDefaultAsync(p => p.UserId == userId);

        if (progression == null) return BadRequest("USER_NOT_FOUND");

        // On suppose que progression.Count = “argent” du joueur
        if (progression.Count < item.Price) return BadRequest("NOT_ENOUGH_MONEY");

        // Vérifier l’inventaire pour cet item
        var entry = await _inventoryDb.Inventories
            .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

        if (entry != null && entry.Quantity >= item.MaxQuantity)
        {
            return BadRequest("INVENTORY_FULL");
        }

        // Débiter le prix + augmenter totalClickValue
        progression.Count -= item.Price;
        progression.TotalClickValue += item.ClickValue;
        _progressionDb.Progressions.Update(progression);
        await _progressionDb.SaveChangesAsync();

        // Ajouter ou augmenter la quantité
        if (entry == null)
        {
            var newEntry = new InventoryEntry(0, userId, itemId, 1);
            await _inventoryDb.Inventories.AddAsync(newEntry);
        }
        else
        {
            var updatedEntry = entry with { Quantity = entry.Quantity + 1 };
            _inventoryDb.Inventories.Update(updatedEntry);
        }

        await _inventoryDb.SaveChangesAsync();

        // Retourner l’inventaire complet de l’utilisateur
        var userInventory = await _inventoryDb.Inventories
            .Where(i => i.UserId == userId)
            .ToListAsync();

        return Ok(userInventory);
    }
}
