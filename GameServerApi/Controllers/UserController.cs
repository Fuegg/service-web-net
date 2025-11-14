using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;


namespace GameServerApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UserController : ControllerBase
{
    private readonly UserContext _db;
    private readonly PasswordService _passwordService;

    public UserController(UserContext ctx, PasswordService passwordService )
    {
        _db = ctx;
        _passwordService = passwordService;
    }

    //GET: api/User/{id}
    [HttpGet("{id}")]
    public async Task<ActionResult<UserPublic>> GetUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        var userPublic = new UserPublic(user.Id, user.Pseudo, user.Role);
        return Ok(userPublic);
    }

    //POST: api/User/Register
    [HttpPost("Register")]
    public async Task<ActionResult<User>> Register([FromBody] UserInfo userInfo)
    {
        if (await _db.Users.AnyAsync(u => u.Pseudo == userInfo.Pseudo))
        {
            return Conflict("Pseudo already exists");
        }
        var newUser = new User(userInfo.Pseudo, "", Role.User);
        newUser.Mdp = _passwordService.HashPassword(newUser, userInfo.Mdp);
        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetUser), new { id = newUser.Id }, newUser);
    }

    //POST: api/User/Login
    [HttpPost("Login")]
    public async Task<ActionResult<UserPublic>> Login([FromBody] UserInfo userInfo)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Pseudo == userInfo.Pseudo);
        if (user == null) return Unauthorized("Pseudo et mot de passe incorrecte");

        bool isPasswordValid = _passwordService.VerifyPassword(user, user.Mdp, userInfo.Mdp);
        if (!isPasswordValid) return Unauthorized("Pseudo et mot de passe incorrecte");

        var userPublic = new UserPublic(user.Id, user.Pseudo, user.Role);
        return Ok(userPublic);
    }

    //PUT: api/User/{id}
    [HttpPut("{id}")]
    public async Task<ActionResult> UpdateUser(int id, [FromBody] UserUpdate userUpdate)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        user.Pseudo = userUpdate.Pseudo ?? user.Pseudo;
        user.Mdp = userUpdate.Mdp ?? user.Mdp;
        user.Role = userUpdate.Role ?? user.Role;
        if (!string.IsNullOrEmpty(userUpdate.Mdp))
            user.Mdp = _passwordService.HashPassword(user, userUpdate.Mdp);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    //DELETE: api/User/{id}
    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteUser(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return NotFound();
        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    //GET: api/User/All
    [HttpGet("All")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllUsers()
    {
        var userPublicList = await _db.Users
            .Select(u => new UserPublic(u.Id, u.Pseudo, u.Role))
            .ToListAsync();
        return Ok(userPublicList);
    }

    //GET: api/User/AllAdmin
    [HttpGet("AllAdmin")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllAdmin()
    {
        var adminPublicList = await _db.Users
            .Where(u => u.Role == Role.Admin)
            .Select(u => new UserPublic(u.Id, u.Pseudo, u.Role))
            .ToListAsync();
        return Ok(adminPublicList);
    }

    //GET: api/User/Search/{Name}
    [HttpGet("Search/{name}")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> SearchUsersByName(string name)
    {
        var matchedUsers = await _db.Users
            .Where(u => u.Pseudo.Contains(name))
            .Select(u => new UserPublic(u.Id, u.Pseudo, u.Role))
            .ToListAsync();
        return Ok(matchedUsers);
    }

}
