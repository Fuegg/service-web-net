using Microsoft.AspNetCore.Mvc;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.EntityFrameworkCore;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class GameController : ControllerBase
{

    //GET: api/Game/Click/{id}
    [HttpGet("Click/{id}")]
    public async Task<ActionResult<ClickResponse>> Click(int id)
    {

    }

    public class ClickResponse
    {
        int Count;
        int Multiplier;
    }

    //GET: api/Game/Progression/{id}
    [HttpGet("Progression/{id}")]
    public async Task<ActionResult<Progression>> Progression(int id)
    {

    }

    //GET: api/Game/Initialize/{id}
    [HttpGet("Initialize/{id}")]
    public async Task<ActionResult<Progression>> Initialize(int id)
    {
        
    }

    //POST: api/Game/Reset/{id}
    [HttpPost("Reset/{id}")]
    public async Task<ActionResult<Progression>> Reset(int id)
    {

    }

    //GET: api/Game/ResetCost/{id}
    [HttpGet("ResetCost/{id}")]
    public async Task<ActionResult<ResetCostResponse>> ResetCost(int id)
    {

    }

    public class ResetCostResponse
    {
        int Cost;
    }

    //GET: api/Game/BestScore
    [HttpGet("BestScore")]
    public async Task<ActionResult<BestScoreResponse>> BestScore()
    {

    }

    public class BestScoreResponse
    {
        int UserId;
        int BestScore;
    }
}
