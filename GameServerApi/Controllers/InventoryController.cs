using Microsoft.AspNetCore.Mvc;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.EntityFrameworkCore;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class InventoryController : ControllerBase
{
    private readonly InventoryEntry _inventoryEntry;
    public InventoryController(InventoryEntry inventoryEntry)
    {
        _inventoryEntry = inventoryEntry;
    }

    //GET : api/Inventory/seed
    [HttpGet("seed")]
    public async Task<ActionResult> SeedInventory()
    {
        var entries = new List<InventoryEntry>
        {
            new InventoryEntry(0, 1, 101, 5),
            new InventoryEntry(0, 1, 102, 3),
            new InventoryEntry(0, 2, 101, 2),
            new InventoryEntry(0, 2, 103, 7)
        };
        await _inventoryEntry.AddRangeAsync(entries);
        await _inventoryEntry.SaveChangesAsync();
        return Ok("Inventory seeded successfully.");
    }
}