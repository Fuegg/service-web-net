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

            var json = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var remoteItems = JsonSerializer.Deserialize<List<ItemDto>>(json, options);
            if (remoteItems == null || remoteItems.Count == 0) return BadRequest(new ErrorResponse("Failed to parse remote items", "SEED_FAILED"));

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
            return BadRequest(new ErrorResponse("Failed to seed inventory", "SEED_FAILED"));
        }
    }

    // GET: api/Inventory/Items
    // Liste tous les objets disponibles à l’achat
    [HttpGet("Items")]
    public async Task<ActionResult<IEnumerable<Item>>> GetItems()
    {
        var items = await _itemDb.Items.ToListAsync();
        if (items.Count == 0) return NotFound(new ErrorResponse("No items found", "NO_ITEMS"));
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
        if (user == null) return BadRequest(new ErrorResponse("User not found", "USER_NOT_FOUND"));

        var item = await _itemDb.Items.FindAsync(itemId);
        if (item == null) return BadRequest(new ErrorResponse("Item not found", "ITEM_NOT_FOUND"));

        var entry = await _inventoryDb.Inventories
            .SingleOrDefaultAsync(i => i.UserId == userId && i.ItemId == itemId);

        var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == userId);
        if (prog == null) return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        if (prog.Count < item.Price)
            return BadRequest(new ErrorResponse("Not enough money to buy the item", "NOT_ENOUGH_MONEY"));


        if (entry != null && entry.Quantity >= item.MaxQuantity)
            return BadRequest(new ErrorResponse("Inventory is full", "INVENTORY_FULL"));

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

        // Mettre à jour TotalClickValue dans Progression (somme clickValue * quantité)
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
                {
                    totalClickValue += cv * inv.Quantity;
                }
            }

            var progression = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == userId);
            if (progression != null)
            {
                progression.TotalClickValue = totalClickValue;
                progression.Count -= item.Price; // Déduire le coût de l'achat
                await _progressionDb.SaveChangesAsync();
            }
        }
        catch
        {
            // ignore; don't fail the purchase if progression update fails
        }

        var userInventoryResult = await _inventoryDb.Inventories
            .Where(i => i.UserId == userId)
            .ToListAsync();

        return Ok(userInventoryResult);
    }

}
