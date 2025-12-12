using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]

public class InventoryController : ControllerBase
{
    private readonly InventoryService _inventoryService;

    public InventoryController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    // Helper pour récupérer l'ID depuis le JWT
    private int? GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
        {
            return null;
        }
        return userId;
    }

    // GET: api/Inventory/Seed
    // Vide Items + Inventories puis insère les objets depuis items.json
    [HttpGet("Seed")]
    [AllowAnonymous]
    public async Task<ActionResult<bool>> Seed()
    {
        try
        {
            var result = await _inventoryService.SeedAsync();
            return Ok(result);
        }
        catch
        {
            return BadRequest(new ErrorResponse("Failed to seed inventory", "SEED_FAILED"));
        }
    }

    // GET: api/Inventory/Items
    // Liste tous les objets disponibles à l’achat
    [HttpGet("Items")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<Item>>> GetItems()
    {
        try
        {
            var items = await _inventoryService.GetItemsAsync();
            return Ok(items);
        }
        catch
        {
            return NotFound(new ErrorResponse("No items found", "NO_ITEMS"));
        }
    }

    // GET: api/Inventory/UserInventory/{userId}
    // Liste tous les objets dans l’inventaire d’un utilisateur
    [HttpGet("UserInventory")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> GetUserInventory()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var inventory = await _inventoryService.GetUserInventoryAsync(userId.Value);

        return Ok(inventory);
    }

    // POST: api/Inventory/Buy/{itemId}
    [HttpPost("Buy/{itemId}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> BuyItem(int itemId)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        try
        {
            var userInventory = await _inventoryService.BuyItemAsync(userId.Value, itemId);
            return Ok(userInventory);
        }
        catch (InvalidOperationException ex)
        {
            // Map service errors to HTTP responses
            return BadRequest(new ErrorResponse(ex.Message, ex.Message));
        }
        catch
        {
            return BadRequest(new ErrorResponse("Failed to buy item", "BUY_FAILED"));
        }
    }
}
