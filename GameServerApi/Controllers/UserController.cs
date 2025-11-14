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
        var userPublic = new UserPublic(user.Id, user.Username, user.Role);
        return Ok(userPublic);
    }

    //public ActionResult<UserPublic> GetUser(int id){
    //    // Renvoi l'utilisateur correspondant à l'id
    //    var user = users.FirstOrDefault(u => u.Id == id);
    //    if (user == null) return NotFound();
    //    var userPublic = new UserPublic(user.Id, user.Pseudo, user.Role);
    //    return Ok(userPublic);
    //}

    //POST: api/User/Register
    [HttpPost("Register")]
    public async Task<ActionResult<User>> Register([FromBody] UserInfo userInfo)
    {
        if (await _db.Users.AnyAsync(u => u.Username == userInfo.Pseudo))
        {
            return Conflict("Pseudo already exists");
        }
        var newUser = new User(userInfo.Pseudo, "", Role.User);
        newUser.Password = _passwordService.HashPassword(newUser, userInfo.Mdp);
        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetUser), new { id = newUser.Id }, newUser);
    }

    //public ActionResult<UserPublic> Register([FromBody] UserInfo userInfo){
    //    // Renvoi l'utilisateur dont on demande la création
    //    if(users.Any(u => u.Pseudo == userInfo.Pseudo)){
    //        return Conflict("Pseudo already exists");
    //    }
    //    var newUser = new User(userInfo.Pseudo, userInfo.Mdp, Role.User);
    //    users.Add(newUser);
    //    var userPublic = new UserPublic(newUser.Id, newUser.Pseudo, newUser.Role);
    //    return CreatedAtAction(nameof(GetUser), new { id = newUser.Id }, userPublic);
    //}

    //POST: api/User/Login
    [HttpPost("Login")]
    public async Task<ActionResult<UserPublic>> Login([FromBody] UserInfo userInfo)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == userInfo.Pseudo);
        if (user == null) return Unauthorized("Pseudo et mot de passe incorrecte");

        bool isPasswordValid = _passwordService.VerifyPassword(user, user.Password, userInfo.Mdp);
        if (!isPasswordValid) return Unauthorized("Pseudo et mot de passe incorrecte");

        var userPublic = new UserPublic(user.Id, user.Username, user.Role);
        return Ok(userPublic);
    }


    //public ActionResult<UserPublic> Login([FromBody] UserInfo userInfo){
    //    // Renvoi l'utilisateur
    //    var user = users.FirstOrDefault(u => u.Pseudo == userInfo.Pseudo && u.Mdp == userInfo.Mdp);
    //    if (user == null) return Unauthorized("Pseudo et mot de passe incorrecte");
    //    var userPublic = new UserPublic(user.Id, user.Pseudo, user.Role);
    //    return Ok(userPublic);
    //}

    //PUT: api/User/{id}
    [HttpPut("{id}")]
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
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(userPublicList);
    }

    //public ActionResult<IEnumerable<UserPublic>> GetAllUsers(){
    //    // Renvoi une liste d'utilisateurs
    //    var userPublicList = users.Select(u => new UserPublic(u.Id, u.Pseudo, u.Role)).ToList();
    //    return Ok(userPublicList);
    //}

    //GET: api/User/AllAdmins
    [HttpGet("AllAdmins")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> GetAllAdmins()
    {
        var adminPublicList = await _db.Users
            .Where(u => u.Role == Role.Admin)
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(adminPublicList);
    }

    //GET: api/User/Search/{Name}
    [HttpGet("Search/{name}")]
    public async Task<ActionResult<IEnumerable<UserPublic>>> SearchUsersByName(string name)
    {
        var matchedUsers = await _db.Users
            .Where(u => u.Username.Contains(name))
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
        return Ok(matchedUsers);
    }

}
