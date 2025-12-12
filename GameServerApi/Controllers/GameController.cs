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
            try
            {
                var userId = GetUserId();
                var result = await _gameService.ClickAsync(userId);
                return Ok(result);
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("Progression")]
        public async Task<IActionResult> Progression()
        {
            try
            {
                var userId = GetUserId();
                var progression = await _gameService.GetProgressionAsync(userId);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("Initialize")]
        public async Task<IActionResult> Initialize()
        {
            try
            {
                var userId = GetUserId();
                var progression = await _gameService.InitializeAsync(userId);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpPost("Reset")]
        public async Task<IActionResult> Reset()
        {
            try
            {
                var userId = GetUserId();
                var progression = await _gameService.ResetAsync(userId);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("ResetCost")]
        public async Task<IActionResult> ResetCost()
        {
            try
            {
                var userId = GetUserId();
                var cost = await _gameService.GetResetCostAsync(userId);
                return Ok(new { Cost = cost });
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("BestScore")]
        public async Task<IActionResult> BestScore()
        {
            try
            {
                var result = await _gameService.GetBestScoreAsync();
                return Ok(result);
            }
            catch (GameException ex)
            {
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }
    }
}
