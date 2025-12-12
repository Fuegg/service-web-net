using GameServerApi.Exceptions;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GameServerApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class GameController : ControllerBase
    {
        private readonly GameService _gameService;

        public GameController(GameService gameService)
        {
            _gameService = gameService;
        }

        // Helper pour récupérer l'ID depuis le JWT
        private int GetUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
                throw new GameException("Token invalide", "INVALID_TOKEN", 401);

            return userId;
        }

        [HttpGet("Click")]
        public async Task<IActionResult> Click()
        {
            var userId = GetUserId();
            var result = await _gameService.ClickAsync(userId);
            return Ok(result);
        }

        [HttpGet("Progression")]
        public async Task<IActionResult> Progression()
        {
            var userId = GetUserId();
            var progression = await _gameService.GetProgressionAsync(userId);
            return Ok(progression);
        }

        [HttpGet("Initialize")]
        public async Task<IActionResult> Initialize()
        {
            var userId = GetUserId();
            var progression = await _gameService.InitializeAsync(userId);
            return Ok(progression);
        }

        [HttpPost("Reset")]
        public async Task<IActionResult> Reset()
        {
            var userId = GetUserId();
            var progression = await _gameService.ResetAsync(userId);
            return Ok(progression);
        }

        [HttpGet("ResetCost")]
        public async Task<IActionResult> ResetCost()
        {
            var userId = GetUserId();
            var cost = await _gameService.GetResetCostAsync(userId);
            return Ok(new { Cost = cost });
        }

        [HttpGet("BestScore")]
        public async Task<IActionResult> BestScore()
        {
            var result = await _gameService.GetBestScoreAsync();
            return Ok(result);
        }
    }
}
