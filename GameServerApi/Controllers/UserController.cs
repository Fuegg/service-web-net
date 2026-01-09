using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Microsoft.AspNetCore.RateLimiting;

namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[EnableRateLimiting("fixed")]
public class UserController : ControllerBase
{
    private readonly UserService _userService;
    private readonly ILogger<UserController> _logger;

    public UserController(UserService userService, ILogger<UserController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    //GET: api/User/{id}
    [HttpGet("{id}")]
    [Authorize]
    public async Task<ActionResult<UserPublic>> GetUser(int id)
    {
        _logger.LogInformation("Tentative de récupération de l'utilisateur avec l'ID {UserId}", id);
        var user = await _userService.GetByIdAsync(id);
        if (user == null)
        {
            _logger.LogWarning("Utilisateur avec l'ID {UserId} non trouvé", id);
            throw new GameException("User not found", "USER_NOT_FOUND", 404);
        }
        _logger.LogInformation("Utilisateur avec l'ID {UserId} trouvé avec succès", id);
        return Ok(UserPublic.FromUser(user));
    }

    //POST: api/User/Register
    [HttpPost("Register")]
    [AllowAnonymous]
    public async Task<ActionResult> Register([FromBody] UserInfo userInfo)
    {
        _logger.LogInformation("Tentative d'enregistrement d'un nouvel utilisateur avec le nom d'utilisateur {Username}", userInfo.Username);
        var (token, user) = await _userService.RegisterAsync(userInfo);
        _logger.LogInformation("Utilisateur {Username} enregistré avec succès", userInfo.Username);
        return Ok(new { token, user });
    }

    //POST: api/User/Login
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult> Login([FromBody] UserInfo userInfo)
    {
        _logger.LogInformation("L'utilisateur {Username} tente de se connecter", userInfo.Username);
        var (token, user) = await _userService.AuthenticateAsync(userInfo);
        _logger.LogInformation("Utilisateur {Username} connecté avec succès", userInfo.Username);
        return Ok(new { token, user });
    }

    //PUT: api/User/{id}
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> UpdateUser(int id, [FromBody] UserUpdate userUpdate)
    {
        _logger.LogInformation("Tentative de mise à jour de l'utilisateur avec l'ID {UserId}", id);
        await _userService.UpdateAsync(id, userUpdate);
        _logger.LogInformation("Utilisateur avec l'ID {UserId} mis à jour avec succès", id);
        return NoContent();
    }

    //DELETE: api/User/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteUser(int id)
    {
        _logger.LogInformation("Tentative de suppression de l'utilisateur avec l'ID {UserId}", id);
        await _userService.DeleteAsync(id);
        _logger.LogInformation("Utilisateur avec l'ID {UserId} supprimé avec succès", id);
        return Ok(true);
    }

    //GET: api/User/All
    [HttpGet("All")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllUsers()
    {
        _logger.LogInformation("Tentative de récupération de tous les utilisateurs");
        var list = await _userService.GetAllAsync();
        _logger.LogInformation("Tous les utilisateurs ont été récupérés avec succès");
        return Ok(list);
    }

    //GET: api/User/AllAdmin
    [HttpGet("AllAdmin")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllAdmin()
    {
        _logger.LogInformation("Tentative de récupération de tous les utilisateurs administrateurs");
        var list = await _userService.GetAllAsync();
        var admins = list.Where(u => u.Role == Role.Admin);
        _logger.LogInformation("Tous les utilisateurs administrateurs ont été récupérés avec succès");
        return Ok(admins);
    }

    //GET: api/User/Search/{name}
    [HttpGet("Search/{name}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> SearchUsersByName(string name)
    {
        _logger.LogInformation("Tentative de recherche d'utilisateurs avec un nom contenant '{Name}'", name);
        var matched = await _userService.SearchByNameAsync(name);
        _logger.LogInformation("Recherche d'utilisateurs avec un nom contenant '{Name}' terminée avec succès", name);
        return Ok(matched);
    }
}