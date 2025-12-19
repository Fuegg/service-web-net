using GameServerApi.Exceptions;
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
    private readonly ILogger<UserService> _logger;

    public UserService(
        UserContext db,
        PasswordService passwordService,
        JwtService jwtService,
        InventoryContext inventoryDb,
        ProgressionContext progressionDb,
        ILogger<UserService> logger)
    {
        _db = db;
        _passwordService = passwordService;
        _jwtService = jwtService;
        _inventoryDb = inventoryDb;
        _progressionDb = progressionDb;
        _logger = logger;
    }

    public async Task<(string Token, UserPublic User)> RegisterAsync(UserInfo userInfo)
    {
        if (await _db.Users.AnyAsync(u => u.Username == userInfo.Username)){
            _logger.LogWarning("Tentative de création d'un utilisateur avec un username existant: {Username}", userInfo.Username);
            throw new GameException("Username already exists", "USERNAME_EXISTS", 409);
        }

        var isFirstUser = !await _db.Users.AnyAsync();
        var defaultRole = isFirstUser ? Role.Admin : Role.User;

        var newUser = new User(userInfo.Username, string.Empty, defaultRole);

        newUser.Password = _passwordService.HashPassword(newUser, userInfo.Password);

        _db.Users.Add(newUser);
        await _db.SaveChangesAsync();

        _logger.LogInformation("Nouvel utilisateur créé: UserId={UserId}, Username={Username}", newUser.Id, newUser.Username);

        var token = _jwtService.GenerateToken(newUser);
        return (token, UserPublic.FromUser(newUser));
    }

    public async Task<(string Token, UserPublic User)> AuthenticateAsync(UserInfo userInfo)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == userInfo.Username);
        if (user == null)
        {
            _logger.LogWarning("Échec d'authentification: username introuvable {Username}", userInfo.Username);
            throw new GameException("Username or password incorrect", "AUTH_FAILED", 401);
        }

        var valid = _passwordService.VerifyPassword(user, user.Password, userInfo.Password);
        if (!valid){
            _logger.LogWarning("Échec d'authentification: mot de passe incorrect pour UserId={UserId}", user.Id);
            throw new GameException("Username or password incorrect", "AUTH_FAILED", 401);
        }

        _logger.LogInformation("Utilisateur authentifié avec succès: UserId={UserId}", user.Id);
        var token = _jwtService.GenerateToken(user);
        return (token, UserPublic.FromUser(user));
    }

    // Retourne null si non trouve
    public Task<User?> GetByIdAsync(int id) => _db.Users.FindAsync(id).AsTask();

    public async Task<IEnumerable<UserPublic>> GetAllAsync()
    {
        _logger.LogInformation("Récupération de tous les utilisateurs");
        return await _db.Users
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
    }

    public async Task<IEnumerable<UserPublic>> SearchByNameAsync(string name)
    {
        _logger.LogInformation("Recherche d'utilisateurs avec nom contenant: {Name}", name);
        return await _db.Users
            .Where(u => u.Username.Contains(name))
            .Select(u => new UserPublic(u.Id, u.Username, u.Role))
            .ToListAsync();
    }

    public async Task UpdateAsync(int id, UserUpdate update)
    {
        var user = await _db.Users.FindAsync(id);

        if (user == null){
            _logger.LogWarning("Tentative de mise à jour d'un utilisateur introuvable: UserId={UserId}", id);
            throw new GameException("User not found", "USER_NOT_FOUND", 404);
        }

        user.Username = update.Username ?? user.Username;
        if (!string.IsNullOrEmpty(update.Password))
            user.Password = _passwordService.HashPassword(user, update.Password);
        user.Role = update.Role ?? user.Role;

        await _db.SaveChangesAsync();
        _logger.LogInformation("Utilisateur mis à jour: UserId={UserId}, Username={Username}", user.Id, user.Username);

    }

    // Supprime l'utilisateur et effectue un nettoyage best-effort des donn�es li�es.
    public async Task DeleteAsync(int id)
    {
        var user = await _db.Users.FindAsync(id);

        if (user == null){
            _logger.LogWarning("Tentative de suppression d'un utilisateur introuvable: UserId={UserId}", id);
            throw new GameException("User not found", "USER_NOT_FOUND", 404);
        }

        try
        {
            var invs = await _inventoryDb.Inventories.Where(i => i.UserId == id).ToListAsync();
            if (invs.Any())
            {
                _inventoryDb.Inventories.RemoveRange(invs);
                await _inventoryDb.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors de la suppression de l'inventaire de UserId={UserId}", id);
        }

        try
        {
            var prog = await _progressionDb.Progressions.FirstOrDefaultAsync(p => p.UserId == id);
            if (prog != null)
            {
                _progressionDb.Progressions.Remove(prog);
                await _progressionDb.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erreur lors de la suppression de la progression de UserId={UserId}", id);
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        _logger.LogInformation("Utilisateur supprimé: UserId={UserId}, Username={Username}", user.Id, user.Username);

    }
}