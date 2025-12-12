using GameServerApi.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace GameServerApi.Services;

public class UserService
{
    private readonly UserContext _db;
    private readonly PasswordService _passwordService;
    private readonly JwtService _jwtService;
    private readonly InventoryContext _inventoryDb;
    private readonly ProgressionContext _progressionDb;

    public UserService(
        UserContext db,
        PasswordService passwordService,
        JwtService jwtService,
        InventoryContext inventoryDb,
        ProgressionContext progressionDb)
    {
        _db = db;
        _passwordService = passwordService;
        _jwtService = jwtService;
        _inventoryDb = inventoryDb;
        _progressionDb = progressionDb;
    }

    public async Task<(bool Success, string? Token, UserPublic? User, string? ErrorCode, string? ErrorMessage)> RegisterAsync(UserInfo userInfo)
    {
        if (await _db.Users.AnyAsync(u => u.Username == userInfo.Username))
            return (false, null, null, "USERNAME_EXISTS", "Username already exists");

        var newUser = new User(userInfo.Username, string.Empty, Role.User);
        newUser.Password = _passwordService.HashPassword(newUser, userInfo.Password);

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();

        var token = _jwtService.GenerateToken(newUser);
        return (true, token, UserPublic.FromUser(newUser), null, null);
    }

    public async Task<(bool Success, string? Token, UserPublic? User, string? ErrorCode, string? ErrorMessage)> AuthenticateAsync(UserInfo userInfo)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == userInfo.Username);
        if (user == null)
            return (false, null, null, "AUTH_FAILED", "Username or password incorrect");

        var valid = _passwordService.VerifyPassword(user, user.Password, userInfo.Password);
        if (!valid)
            return (false, null, null, "AUTH_FAILED", "Username or password incorrect");

        var token = _jwt_service_wrapper(user);
        return (true, token, UserPublic.FromUser(user), null, null);
    }

    // Retourne null si non trouvé
    public Task<User?> GetByIdAsync(int id) => _db.Users.FindAsync(id).AsTask();

    public async Task<IEnumerable<UserPublic>> GetAllAsync()
    {
        return await _db.Users
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
    }

    public async Task<IEnumerable<UserPublic>> SearchByNameAsync(string name)
    {
        return await _db.Users
            .Where(u => u.Username.Contains(name))
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
    }

    public async Task<bool> UpdateAsync(int id, UserUpdate update)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return false;

        user.Username = update.Username ?? user.Username;
        if (!string.IsNullOrEmpty(update.Password))
            user.Password = _passwordService.HashPassword(user, update.Password);
        user.Role = update.Role ?? user.Role;

        await _db.SaveChangesAsync();
        return true;
    }

    // Supprime l'utilisateur et effectue un nettoyage best-effort des données liées.
    public async Task<bool> DeleteAsync(int id)
    {
        var user = await _db.Users.FindAsync(id);
        if (user == null) return false;

        // cleanup inventories (best-effort)
        try
        {
            var invs = await _inventoryDb.Inventories.Where(i => i.UserId == id).ToListAsync();
            if (invs.Any())
            {
                _inventoryDb.Inventories.RemoveRange(invs);
                await _inventoryDb.SaveChangesAsync();
            }
        }
        catch
        {
            // ignore best-effort
        }

        // cleanup progression (best-effort)
        try
        {
            var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
            if (prog != null)
            {
                _progressionDb.Progressions.Remove(prog);
                await _progressionDb.SaveChangesAsync();
            }
        }
        catch
        {
            // ignore best-effort
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        return true;
    }

    // Helper local pour générer token et garder AuthenticateAsync lisible
    private string _jwt_service_wrapper(User user)
    {
        return _jwtService.GenerateToken(user);
    }
}