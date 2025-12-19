using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.RateLimiting;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[EnableRateLimiting("user-limit")]

public class InventoryController : ControllerBase
{
    private readonly InventoryService _inventoryService;

    public InventoryController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    // Helper pour récupérer l'ID depuis le JWT
    private int GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
            throw new GameException("Invalid or missing token", "INVALID_TOKEN", 401);
        return userId;
    }

    // GET: api/Inventory/Seed
    // Vide Items + Inventories puis insère les objets depuis items.json
    [HttpGet("Seed")]
    [AllowAnonymous]
    [DisableRateLimiting]
    public async Task<ActionResult<bool>> Seed()
    {
        var result = await _inventoryService.SeedAsync();
        return Ok(result);
    }

    // GET: api/Inventory/Items
    // Liste tous les objets disponibles à l’achat
    [HttpGet("Items")]
    [AllowAnonymous]
    [DisableRateLimiting]
    public async Task<ActionResult<IEnumerable<Item>>> GetItems()
    {
        var items = await _inventoryService.GetItemsAsync();
        return Ok(items);
    }

    // GET: api/Inventory/UserInventory/{userId}
    // Liste tous les objets dans l’inventaire d’un utilisateur
    [HttpGet("UserInventory")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> GetUserInventory()
    {
        var userId = GetUserId();
        var inventory = await _inventoryService.GetUserInventoryAsync(userId);
        return Ok(inventory);
    }

    // POST: api/Inventory/Buy/{itemId}
    [HttpPost("Buy/{itemId}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> BuyItem(int itemId)
    {
        var userId = GetUserId();
        var userInventory = await _inventoryService.BuyItemAsync(userId, itemId);
        return Ok(userInventory);
    }
}
