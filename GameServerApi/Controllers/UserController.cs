using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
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
        if (user == null) return NotFound();
        return Ok(UserPublic.FromUser(user));
    }

    //POST: api/User/Register
    [HttpPost("Register")]
    [AllowAnonymous]
    public async Task<ActionResult> Register([FromBody] UserInfo userInfo)
    {
        var (Success, Token, User, ErrorCode, ErrorMessage) = await _userService.RegisterAsync(userInfo);
        if (!Success)
        {
            if (ErrorCode == "USERNAME_EXISTS") return Conflict(new ErrorResponse(ErrorMessage ?? "Username exists", ErrorCode));
            return BadRequest(new ErrorResponse(ErrorMessage ?? "Registration failed", ErrorCode ?? "REGISTER_FAILED"));
        }

        return Ok(new { token = Token, user = User });
    }

    //POST: api/User/Login
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult> Login([FromBody] UserInfo userInfo)
    {
        var (Success, Token, User, ErrorCode, ErrorMessage) = await _userService.AuthenticateAsync(userInfo);
        if (!Success) return Unauthorized(new ErrorResponse(ErrorMessage ?? "Authentication failed", ErrorCode ?? "AUTH_FAILED"));
        return Ok(new { token = Token, user = User });
    }

    //PUT: api/User/{id}
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> UpdateUser(int id, [FromBody] UserUpdate userUpdate)
    {
        var ok = await _userService.UpdateAsync(id, userUpdate);
        if (!ok) return NotFound();
        return NoContent();
    }

    //DELETE: api/User/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteUser(int id)
    {
        var ok = await _userService.DeleteAsync(id);
        if (!ok) return NotFound();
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