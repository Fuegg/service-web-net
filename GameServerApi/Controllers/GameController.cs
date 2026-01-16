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

        // --- GESTION DU CACHE ET DÉLAI ---
        private static int _cachedBestScore = -1;

        // AJOUT : Timestamp de la dernière notification envoyée
        private static DateTime _lastNotificationTime = DateTime.MinValue;
        // AJOUT : Délai minimum entre deux notifications (en secondes)
        private const int NotificationDelaySeconds = 1;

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

        private int GetUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
            {
                _logger.LogWarning("JWT invalide ou manquant.");
                throw new GameException("Token invalide", "INVALID_TOKEN", 401);
            }
            return userId;
        }

        private string GetUserName()
        {
            var username = User.FindFirst(ClaimTypes.Name)?.Value;
            return string.IsNullOrEmpty(username) ? "Un joueur" : username;
        }

        private async Task EnsureCacheInitializedAsync()
        {
            if (_cachedBestScore == -1)
            {
                var bestScoreDto = await _gameService.GetBestScoreAsync();
                lock (_scoreLock)
                {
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

            try
            {
                await EnsureCacheInitializedAsync();
                var result = await _gameService.ClickAsync(userId);

                bool shouldNotify = false;

                lock (_scoreLock)
                {
                    // Si le score actuel bat le record global
                    if (result.Count > _cachedBestScore)
                    {
                        // 1. On met TOUJOURS à jour le cache (le serveur doit être à jour)
                        _cachedBestScore = result.Count;

                        // 2. On vérifie si le délai est écoulé pour ne pas spammer
                        var now = DateTime.UtcNow;
                        if ((now - _lastNotificationTime).TotalSeconds >= NotificationDelaySeconds)
                        {
                            shouldNotify = true;
                            _lastNotificationTime = now; // On reset le chrono
                        }
                    }
                }

                // Envoi de la notification uniquement si le délai est respecté
                if (shouldNotify)
                {
                    _logger.LogInformation("Notification High Score envoyée ! Joueur={UserName}, Score={Score}", username, result.Count);

                    await _hubContext.Clients.All.SendAsync(
                        "NewHighScore", username, result.Count);
                }

                return Ok(result);
            }
            catch (GameException ex)
            {
                _logger.LogError(ex, "Erreur clic UserId={UserId}", userId);
                return StatusCode(ex.StatusCode, new { ex.Message, ex.Code });
            }
        }

        // --- Le reste du fichier est inchangé ---

        [HttpGet("Progression")]
        public async Task<IActionResult> Progression()
        {
            var userId = GetUserId();
            try { return Ok(await _gameService.GetProgressionAsync(userId)); }
            catch (GameException ex) { return StatusCode(ex.StatusCode, new { ex.Message, ex.Code }); }
        }

        [HttpGet("Initialize")]
        public async Task<IActionResult> Initialize()
        {
            var userId = GetUserId();
            try { return Ok(await _gameService.InitializeAsync(userId)); }
            catch (GameException ex) { return StatusCode(ex.StatusCode, new { ex.Message, ex.Code }); }
        }

        [HttpPost("Reset")]
        public async Task<IActionResult> Reset()
        {
            var userId = GetUserId();
            try
            {
                var progression = await _gameService.ResetAsync(userId);
                var username = GetUserName();
                // Ici pas de délai, car le Reset est un événement rare
                await _hubContext.Clients.All.SendAsync("PlayerReset", username, progression.BestScore);
                return Ok(progression);
            }
            catch (GameException ex) { return StatusCode(ex.StatusCode, new { ex.Message, ex.Code }); }
        }

        [HttpGet("ResetCost")]
        public async Task<IActionResult> ResetCost()
        {
            var userId = GetUserId();
            try { return Ok(new { Cost = await _gameService.GetResetCostAsync(userId) }); }
            catch (GameException ex) { return StatusCode(ex.StatusCode, new { ex.Message, ex.Code }); }
        }

        [HttpGet("BestScore")]
        public async Task<IActionResult> BestScore()
        {
            try
            {
                var result = await _gameService.GetBestScoreAsync();
                lock (_scoreLock)
                {
                    if (result.BestScore > _cachedBestScore) _cachedBestScore = result.BestScore;
                }
                return Ok(result);
            }
            catch (GameException ex) { return StatusCode(ex.StatusCode, new { ex.Message, ex.Code }); }
        }
    }
}