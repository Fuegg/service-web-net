using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]

public class UserController : ControllerBase
{
    private readonly UserContext _db;
    private readonly PasswordService _passwordService;
    private readonly JwtService _jwtService;

    private readonly InventoryContext _inventoryDb;
    private readonly ProgressionContext _progressionDb;

    public UserController(UserContext ctx, PasswordService passwordService, JwtService jwtService, InventoryContext inventoryContext, ProgressionContext progressionContext)
    {
        _db = ctx;
        _passwordService = passwordService;
        _jwtService = jwtService;
        _inventoryDb = inventoryContext;
        _progressionDb = progressionContext;
    }

    //GET: api/User/{id}
    [HttpGet("{id}")]
    [Authorize]
    public async Task<ActionResult<UserPublic>> GetUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        var userPublic = new UserPublic(user.Id, user.Username, user.Role);
        return Ok(userPublic);
    }

    //POST: api/User/Register
    [HttpPost("Register")]
    [AllowAnonymous]
    public async Task<ActionResult> Register([FromBody] UserInfo userInfo)
    {
        if (await _db.Users.AnyAsync(u => u.Username == userInfo.Username))
            return Conflict("Username already exists");

        var newUser = new User(userInfo.Username, "", Role.User);
        newUser.Password = _passwordService.HashPassword(newUser, userInfo.Password);

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();

        var token = _jwtService.GenerateToken(newUser);

        return Ok(new { token = token, user = UserPublic.FromUser(newUser) });
    }

    //POST: api/User/Login
    [HttpPost("Login")]
    [AllowAnonymous]
    public async Task<ActionResult<UserPublic>> Login([FromBody] UserInfo userInfo)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == userInfo.Username);
        if (user == null) return Unauthorized("Username et mot de passe incorrecte");

        bool isPasswordValid = _passwordService.VerifyPassword(user, user.Password, userInfo.Password);
        if (!isPasswordValid) return Unauthorized("Username et mot de passe incorrecte");


        var token = _jwtService.GenerateToken(user);

        return Ok(new { token = token, user = UserPublic.FromUser(user) });
    }

    //PUT: api/User/{id}
    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> UpdateUser(int id, [FromBody] UserUpdate userUpdate)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.Username = userUpdate.Username ?? user.Username;
        user.Password = userUpdate.Password ?? user.Password;
        user.Role = userUpdate.Role ?? user.Role;
        if (!string.IsNullOrEmpty(userUpdate.Password))
            user.Password = _passwordService.HashPassword(user, userUpdate.Password);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    //DELETE: api/User/{id}
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();

        // Remove inventories belonging to the user
        try
        {
            var userInventories = await _inventoryDb.Inventories.Where(i => i.UserId == id).ToListAsync();
            if (userInventories.Any())
            {
                _inventoryDb.Inventories.RemoveRange(userInventories);
                await _inventoryDb.SaveChangesAsync();
            }
        }
        catch
        {
            // ignore; proceed with best-effort cleanup
        }

        // Remove progression belonging to the user
        try
        {
            var progression = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
            if (progression != null)
            {
                _progressionDb.Progressions.Remove(progression);
                await _progressionDb.SaveChangesAsync();
            }
        }
        catch
        {
            // ignore; proceed with best-effort cleanup
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return Ok(true);
    }

    //GET: api/User/All
    [HttpGet("All")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllUsers()
    {
        var userPublicList = await _db.Users
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(userPublicList);
    }

    //GET: api/User/AllAdmin
    [HttpGet("AllAdmin")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllAdmin()
    {
        var adminPublicList = await _db.Users
            .Where(u => u.Role == Role.Admin)
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(adminPublicList);
    }

    //GET: api/User/Search/{Name}
    [HttpGet("Search/{name}")]
    [Authorize]
    public async Task<ActionResult<IEnumerable<UserPublic>>> SearchUsersByName(string name)
    {
        var matchedUsers = await _db.Users
            .Where(u => u.Username.Contains(name))
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(matchedUsers);
    }


}
