using Microsoft.AspNetCore.Mvc;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.EntityFrameworkCore;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class GameController : ControllerBase
{
    private readonly ProgressionContext _db;

    public GameController(ProgressionContext ctx)
    {
        _db = ctx;
    }

    //GET: api/Game/Click/{id}
    [HttpGet("Click/{id}")]
    public async Task<ActionResult<ClickResponse>> Click(int id)
    {
        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
        if (progression == null) return NotFound(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));

        // augmenter le compteur selon le multiplicateur
        progression.Count += progression.Multiplier;
        progression.TotalClickValue += progression.Multiplier;
        // mettre à jour le meilleur score
        if (progression.Count > progression.BestScore)
        {
            progression.BestScore = progression.Count;
        }

        await _db.SaveChangesAsync();

        var response = new ClickResponse
        {
            Count = progression.Count,
            Multiplier = progression.Multiplier
        };

        return Ok(response);
    }

    public class ClickResponse
    {
        public int Count { get; set; }
        public int Multiplier { get; set; }
    }

    //GET: api/Game/Progression/{id}
    [HttpGet("Progression/{id}")]
    public async Task<ActionResult<Progression>> Progression(int id)
    {
        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
        if (progression == null) return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));
        return Ok(progression);

    }

    //GET: api/Game/Initialize/{id}
    [HttpGet("Initialize/{id}")]
    public async Task<ActionResult<Progression>> Initialize(int id)
    {
        var existingProgression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
        if (existingProgression != null)
        {
            return BadRequest(new ErrorResponse("User already has a progression", "PROGRESSION_EXISTS"));
        }
        var newProgression = new Progression
        {
            UserId = id,
            Count = 0,
            Multiplier = 1,
            BestScore = 0
        };
        _db.Progressions.Add(newProgression);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (Exception)
        {
            return BadRequest(new ErrorResponse("Failed to initialize progression", "INITIALIZATION_FAILED"));
        }
        return Ok(newProgression);
    }

    //POST: api/Game/Reset/{id}
    [HttpPost("Reset/{id}")]
    public async Task<ActionResult<Progression>> Reset(int id)
    {
        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
        if (progression == null)
        {
            return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));
        }

        var cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
        if (progression.Count < cost)
        {
            return BadRequest(new ErrorResponse("Not enough clicks to reset", "INSUFFICIENT_CLICKS"));
        }

        progression.Count = 0;
        progression.Multiplier += 1;
        progression.TotalClickValue = 0;
        await _db.SaveChangesAsync();
        return Ok(progression);

    }

    //GET: api/Game/ResetCost/{id}
    [HttpGet("ResetCost/{id}")]
    public async Task<ActionResult<ResetCostResponse>> ResetCost(int id)
    {
        var progression = await _db.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
        if (progression == null)
        {
            return BadRequest(new ErrorResponse("User does not have a progression", "NO_PROGRESSION"));
        }

        var cost = (int)Math.Ceiling(100 * Math.Pow(1.5, progression.Multiplier - 1));
        var response = new ResetCostResponse
        {
            Cost = cost
        };

        return Ok(response);
    }

    public class ResetCostResponse
    {
        public int Cost { get; set; }
    }

    //GET: api/Game/BestScore
    [HttpGet("BestScore")]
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
