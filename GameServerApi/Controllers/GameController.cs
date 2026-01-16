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

        // -1 signifie que le cache n'a pas encore été chargé depuis la DB
        private static int _cachedBestScore = -1;
        // Verrou pour éviter les problèmes d'accès concurrents (Thread-Safety)
        private static readonly object _scoreLock = new object();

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
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                _logger.LogWarning("JWT invalide ou manquant pour la requête.");
                throw new GameException("Token invalide", "INVALID_TOKEN", 401);
            }

            // _logger.LogDebug("UserId récupéré depuis le JWT : {UserId}", userId);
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

        // Méthode pour initialiser le cache au premier démarrage ou redémarrage
        private async Task EnsureCacheInitializedAsync()
        {
            // Si le cache est à -1, on doit aller chercher la vraie valeur en base
            if (_cachedBestScore == -1)
            {
                var bestScoreDto = await _gameService.GetBestScoreAsync();

                lock (_scoreLock)
                {
                    // Double check dans le lock pour être sûr
                    if (_cachedBestScore == -1)
                    {
                        _cachedBestScore = bestScoreDto.BestScore;
                        _logger.LogInformation("Cache HighScore initialisé à : {Score}", _cachedBestScore);
                    }
                }
            }
        }

        [HttpGet("Click")]
        [EnableRateLimiting("click-limit")]
        public async Task<IActionResult> Click()
        {
            var userId = GetUserId();
            var username = GetUserName();
            // _logger.LogInformation("UserId={UserId} a effectué un clic.", userId);

            try
            {
                // 1. On s'assure que le cache est à jour avec la DB avant de comparer
                await EnsureCacheInitializedAsync();

                var result = await _gameService.ClickAsync(userId);

                // 2. Vérification du High Score
                bool isNewRecord = false;

                lock (_scoreLock)
                {
                    if (result.Count > _cachedBestScore)
                    {
                        _cachedBestScore = result.Count;
                        isNewRecord = true;
                    }
                }

                // 3. Notification temps réel si record battu
                if (isNewRecord)
                {
                    _logger.LogInformation(
                        "Nouveau High Score ! UserName={UserName}, Score={Score}", username, result.Count);

                    await _hubContext.Clients.All.SendAsync(
                        "NewHighScore",username, result.Count );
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
            // _logger.LogInformation("Récupération de la progression pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.GetProgressionAsync(userId);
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
            // _logger.LogInformation("Initialisation de la progression pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.InitializeAsync(userId);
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
            // _logger.LogInformation("Reset de progression demandé pour UserId={UserId}", userId);

            try
            {
                var progression = await _gameService.ResetAsync(userId);
                var username = GetUserName();

                // Notification système lors d'un reset (Prestige)
                await _hubContext.Clients.All.SendAsync(
                    "ReceiveMessage",
                    "SYSTEM",
                    $"{username} a reset son score de {progression.BestScore} points !"
                );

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
            // _logger.LogInformation("Demande du coût de reset pour UserId={UserId}", userId);

            try
            {
                var cost = await _gameService.GetResetCostAsync(userId);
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
            // _logger.LogInformation("Récupération du meilleur score global");

            try
            {
                var result = await _gameService.GetBestScoreAsync();

                // Petite optimisation : si on récupère le score ici, autant mettre à jour le cache
                lock (_scoreLock)
                {
                    if (result.BestScore > _cachedBestScore)
                    {
                        _cachedBestScore = result.BestScore;
                    }
                }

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