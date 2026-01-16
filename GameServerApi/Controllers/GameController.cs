using GameServerApi.Exceptions;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using GameServerApi.Hubs;

namespace GameServerApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class GameController : ControllerBase
    {
        private readonly GameService _gameService;
        private readonly ILogger<GameController> _logger;
        private readonly IHubContext<ChatHub> _hubContext;
        private static int _cachedBestScore = 0;

        public GameController(
    GameService gameService,
    ILogger<GameController> logger,
    IHubContext<ChatHub> hubContext)
{
    _gameService = gameService;
    _logger = logger;
    _hubContext = hubContext;
}
        // Helper pour récupérer l'ID depuis le JWT
        private int GetUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId)){
                _logger.LogWarning("JWT invalide ou manquant pour la requête.");
                throw new GameException("Token invalide", "INVALID_TOKEN", 401);
            }

            _logger.LogDebug("UserId récupéré depuis le JWT : {UserId}", userId);
            return userId;
        }

        private string GetUserName()
        {
            var username = User.FindFirst(ClaimTypes.Name)?.Value;

            if (string.IsNullOrEmpty(username))
            {
                _logger.LogWarning("Username manquant dans le JWT.");
                return "Un joueur";
            }

            return username;
        }

        [HttpGet("Click")]
        [EnableRateLimiting("click-limit")]
        public async Task<IActionResult> Click()
        {
            var userId = GetUserId();
            var username = GetUserName();
            _logger.LogInformation("UserId={UserId} a effectué un clic.", userId);

             try
            {
                var result = await _gameService.ClickAsync(userId);
                _logger.LogInformation(
                    "Résultat du clic pour UserId={UserId} : Count={Count}, Multiplier={Multiplier}, CachedBestScore={CachedBestScore}", 
                    userId, result.Count, result.Multiplier, _cachedBestScore
                );
                    if (result.Count > _cachedBestScore)
            {
                _cachedBestScore = result.Count;

                _logger.LogInformation(
                    "Nouveau High Score ! UserName={UserName}, Score={Score}", username, result.Count);

                await _hubContext.Clients.All.SendAsync(
                    "NewHighScore",
                    new { UserName = username, Score = result.Count }
                );
                
                }
            return Ok(result);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors du clic pour UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("Progression")]
        public async Task<IActionResult> Progression()
        {
            var userId = GetUserId();
            _logger.LogInformation("Récupération de la progression pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.GetProgressionAsync(userId);
                _logger.LogDebug("Progression récupérée pour UserId={UserId} : Count={Count}, Multiplier={Multiplier}, BestScore={BestScore}", 
                    userId, progression.Count, progression.Multiplier, progression.BestScore);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération de la progression pour UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("Initialize")]
        public async Task<IActionResult> Initialize()
        {
            var userId = GetUserId();
            _logger.LogInformation("Initialisation de la progression pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.InitializeAsync(userId);
                _logger.LogDebug("Progression initialisée pour UserId={UserId} : Count={Count}, Multiplier={Multiplier}, BestScore={BestScore}", 
                    userId, progression.Count, progression.Multiplier, progression.BestScore);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors de l'initialisation de la progression pour UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpPost("Reset")]
        public async Task<IActionResult> Reset()
        {
            var userId = GetUserId();
            _logger.LogInformation("Reset de progression demandé pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.ResetAsync(userId);
                var username = GetUserName();
                await _hubContext.Clients.All.SendAsync(
                "ReceiveMessage",
                "SYSTEM",
                $"{username} a reset son score de {progression.BestScore} points !"
            );

                _logger.LogDebug("Progression reset pour UserId={UserId} : Count={Count}, Multiplier={Multiplier}, TotalClickValue={TotalClickValue}", 
                    userId, progression.Count, progression.Multiplier, progression.TotalClickValue);
                return Ok(progression);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors du reset pour UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("ResetCost")]
        public async Task<IActionResult> ResetCost()
        {
            var userId = GetUserId();
            _logger.LogInformation("Demande du coût de reset pour UserId={UserId}", userId);

            try
            {
                var cost = await _gameService.GetResetCostAsync(userId);
                _logger.LogDebug("Coût de reset pour UserId={UserId} : {Cost}", userId, cost);
                return Ok(new { Cost = cost });
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors du reset du cost pour UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        [HttpGet("BestScore")]
        public async Task<IActionResult> BestScore()
        {
            _logger.LogInformation("Récupération du meilleur score global");

            try
            {
                var result = await _gameService.GetBestScoreAsync();
                _logger.LogDebug("Meilleur score récupéré : UserId={UserId}, BestScore={BestScore}", result.UserId, result.BestScore);
                return Ok(result);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur lors de la récupération du meilleur score");
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }
    }
}
