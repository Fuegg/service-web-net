using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;


namespace GameServerApi.Controllers;


[Route("api/[controller]")]
[ApiController]
[Authorize]
public class GameController : ControllerBase
{
    private readonly ProgressionContext _db;
    private readonly InventoryContext _inventoryDb;
    private readonly ItemContext _itemDb;

    public GameController(ProgressionContext ctx, InventoryContext inventoryDb, ItemContext itemDb)
    {
        _db = ctx;
        _inventoryDb = inventoryDb;
        _itemDb = itemDb;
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


    //GET: api/Game/Click/{id}
    [HttpGet("Click")]
    [Authorize]
    public async Task<ActionResult<ClickResponse>> Click()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized("Token invalide");

        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == userId.Value);
        if (progression == null) return NotFound(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        var itemBonus = progression.TotalClickValue;
        var increment = progression.Multiplier * itemBonus + progression.Multiplier;
        progression.Count += increment;
        progression.BestScore = Math.Max(progression.BestScore, progression.Count);

        await _db.SaveChangesAsync();

        return Ok(new ClickResponse
        {
            Count = progression.Count,
            Multiplier = progression.Multiplier
        });
    }

    public class ClickResponse
    {
        public int Count { get; set; }
        public int Multiplier { get; set; }
    }

    //GET: api/Game/Progression/{id}
    [HttpGet("Progression")]
    [Authorize]
    public async Task<ActionResult<Progression>> Progression()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized("Token invalide");

        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == userId.Value);
        if (progression == null) return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        return Ok(progression);
    }

    //GET: api/Game/Initialize/{id}
    [HttpGet("Initialize")]
    [Authorize]
    public async Task<ActionResult<Progression>> Initialize()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized("Token invalide");

        var existingProgression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == userId.Value);
        if (existingProgression != null)
            return BadRequest(new ErrorResponse("User already has a progression", "PROGRESSION_EXISTS"));

        var newProgression = new Progression
        {
            UserId = userId.Value,
            Count = 0,
            Multiplier = 1,
            BestScore = 0,
            TotalClickValue = 0
        };

        _db.Progressions.Add(newProgression);
        await _db.SaveChangesAsync();

        return Ok(newProgression);
    }

    //POST: api/Game/Reset/{id}
    [HttpPost("Reset")]
    [Authorize]
    public async Task<ActionResult<Progression>> Reset()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized("Token invalide");

        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == userId.Value);
        if (progression == null) return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        var cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
        if (progression.Count < cost) return BadRequest(new ErrorResponse("Not enough clicks to reset", "INSUFFICIENT_CLICKS"));

        var inventories = await _inventoryDb.Inventories
            .Where(i => i.UserId == userId.Value)
            .ToListAsync();
        if (inventories.Count > 0)
        {
            _inventoryDb.Inventories.RemoveRange(inventories);
            await _inventoryDb.SaveChangesAsync();
        }

        progression.Count = 0;
        progression.Multiplier += 1;
        progression.TotalClickValue = 0;
        await _db.SaveChangesAsync();

        return Ok(progression);
    }


    //GET: api/Game/ResetCost/{id}
    [HttpGet("ResetCost")]
    [Authorize]
    public async Task<ActionResult<ResetCostResponse>> ResetCost()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized("Token invalide");

        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == userId.Value);
        if (progression == null)
            return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        var cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
        return Ok(new ResetCostResponse { Cost = cost });
    }

    public class ResetCostResponse
    {
        public int Cost { get; set; }
    }

    //GET: api/Game/BestScore
    [HttpGet("BestScore")]
    [Authorize]
    public async Task<ActionResult<BestScoreResponse>> BestScore()
    {
        var bestProgression = await _db.Progressions
            .OrderByDescending(p => p.BestScore)
            .FirstOrDefaultAsync();
        if (bestProgression == null)
        {
            return NotFound(new ErrorResponse("No progressions found", "NO_PROGRESSIONS"));
        }
        var response = new BestScoreResponse
        {
            UserId = bestProgression.UserId,
            BestScore = bestProgression.BestScore   
        };
        return Ok(response);
    }

    public class BestScoreResponse
    {
        public int UserId { get; set; }
        public int BestScore { get; set; }
    }
}
