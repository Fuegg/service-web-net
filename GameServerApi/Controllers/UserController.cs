using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using Microsoft.AspNetCore.RateLimiting;

namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[EnableRateLimiting("fixed")]
public class UserController : ControllerBase
{
    private readonly UserService _userService;

    public UserController(UserService userService)
    {
        _userService = userService;
    }

    //GET: api/User/{id}
    [HttpGet("{id}")]
    [Authorize]
    public async Task<ActionResult<UserPublic>> GetUser(int id)
    {
        var user = await _userService.GetByIdAsync(id);
        if (user == null)
            throw new GameException("User not found", "USER_NOT_FOUND", 404);
        return Ok(UserPublic.FromUser(user));
    }

    //POST: api/User/Register
    [HttpPost("Register")]
    [AllowAnonymous]
    public async Task<ActionResult> Register([FromBody] UserInfo userInfo)
    {
        var (token, user) = await _userService.RegisterAsync(userInfo);
        return Ok(new { token, user });
    }

    //POST: api/User/Login
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult> Login([FromBody] UserInfo userInfo)
    {
        var (token, user) = await _userService.AuthenticateAsync(userInfo);
        return Ok(new { token, user });
    }

    //PUT: api/User/{id}
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> UpdateUser(int id, [FromBody] UserUpdate userUpdate)
    {
        await _userService.UpdateAsync(id, userUpdate);
        return NoContent();
    }

    //DELETE: api/User/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteUser(int id)
    {
        await _userService.DeleteAsync(id);
        return Ok(true);
    }

    //GET: api/User/All
    [HttpGet("All")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllUsers()
    {
        var list = await _userService.GetAllAsync();
        return Ok(list);
    }

    //GET: api/User/AllAdmin
    [HttpGet("AllAdmin")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllAdmin()
    {
        var list = await _userService.GetAllAsync();
        var admins = list.Where(u => u.Role == Role.Admin);
        return Ok(admins);
    }

    //GET: api/User/Search/{name}
    [HttpGet("Search/{name}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> SearchUsersByName(string name)
    {
        var matched = await _userService.SearchByNameAsync(name);
        return Ok(matched);
    }
}