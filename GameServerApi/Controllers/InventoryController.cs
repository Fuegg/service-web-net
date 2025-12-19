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
    private readonly ILogger<InventoryController> _logger;

    public InventoryController(InventoryService inventoryService,ILogger<InventoryController> logger)
    {
        _inventoryService = inventoryService;
        _logger = logger;
    }

    // Helper pour récupérer l'ID depuis le JWT
    private int GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId)){
            _logger.LogWarning("JWT invalide ou manquant pour la requête.");
            throw new GameException("Invalid or missing token", "INVALID_TOKEN", 401);
        }
        _logger.LogDebug("UserId récupéré depuis le JWT : {UserId}", userId);
        return userId;
    }

    // GET: api/Inventory/Seed
    // Vide Items + Inventories puis insère les objets depuis items.json
    [HttpGet("Seed")]
    [AllowAnonymous]
    [DisableRateLimiting]
    public async Task<ActionResult<bool>> Seed()
    {
        _logger.LogInformation("SeedAsync appelé via l'API Inventory/Seed.");
        var result = await _inventoryService.SeedAsync();
        _logger.LogInformation("SeedAsync terminé avec succès.");
        return Ok(result);
    }

    // GET: api/Inventory/Items
    // Liste tous les objets disponibles à l’achat
    [HttpGet("Items")]
    [AllowAnonymous]
    [DisableRateLimiting]
    public async Task<ActionResult<IEnumerable<Item>>> GetItems()
    {
        _logger.LogInformation("Récupération de tous les items via Inventory/Items.");
        var items = await _inventoryService.GetItemsAsync();
        _logger.LogInformation("{Count} items récupérés.", items.Count);
        return Ok(items);
    }

    // GET: api/Inventory/UserInventory/{userId}
    // Liste tous les objets dans l’inventaire d’un utilisateur
    [HttpGet("UserInventory")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> GetUserInventory()
    {
        var userId = GetUserId();
        _logger.LogInformation("Récupération de l'inventaire pour UserId={UserId}.", userId);
        var inventory = await _inventoryService.GetUserInventoryAsync(userId);
        _logger.LogInformation("Inventaire récupéré : {Count} items pour UserId={UserId}.", inventory.Count, userId);
        return Ok(inventory);
    }

    // POST: api/Inventory/Buy/{itemId}
    [HttpPost("Buy/{itemId}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<InventoryEntry>>> BuyItem(int itemId)
    {
        var userId = GetUserId();
        _logger.LogInformation("Tentative d'achat de ItemId={ItemId} pour UserId={UserId}.", itemId, userId);
        var userInventory = await _inventoryService.BuyItemAsync(userId, itemId);
        _logger.LogInformation("Achat terminé : UserId={UserId} possède maintenant {Count} items dans l'inventaire.", userId, userInventory.Count);
        return Ok(userInventory);
    }
}
