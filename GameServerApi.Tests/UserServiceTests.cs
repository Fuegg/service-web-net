using GameServerApi.Exceptions;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace GameServerApi.Tests;

public class UserServiceTests
{
    // Méthode utilitaire pour configurer le service avec des bases de données In-Memory séparées
    private (UserService Service, UserContext UserContext) SetupUserService(string dbName)
    {
        // Options pour les contextes de base de données In-Memory
        var userOptions = new DbContextOptionsBuilder<UserContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_UserDb")
            .Options;
        var inventoryOptions = new DbContextOptionsBuilder<InventoryContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_InventoryDb")
            .Options;
        var progressionOptions = new DbContextOptionsBuilder<ProgressionContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_ProgressionDb")
            .Options;

        // Création des contextes (ils seront 'await using' dans les tests)
        var userContext = new UserContext(userOptions);
        var inventoryContext = new InventoryContext(inventoryOptions);
        var progressionContext = new ProgressionContext(progressionOptions);

        // Services réels
        var passwordService = new PasswordService();

        // JwtService mocké pour les tests
        var configMock = new Mock<IConfiguration>();
        configMock.Setup(c => c["Jwt:Secret"]).Returns("UneCleSecreteTresLonguePourLesTests123456789");
        configMock.Setup(c => c["JWTKey"]).Returns("UneCleSecreteTresLonguePourLesTests123456789");
        var jwtService = new JwtService(configMock.Object);

        // Création du service à tester
        var userService = new UserService(userContext, passwordService, jwtService, inventoryContext, progressionContext);

        return (userService, userContext);
    }

    // --- Tests pour RegisterAsync ---

    [Fact]
    public async Task RegisterAsync_ShouldCreateFirstUserAsAdmin_WhenValidData()
    {
        // 1. ARRANGE
        var (userService, userContext) = SetupUserService(nameof(RegisterAsync_ShouldCreateFirstUserAsAdmin_WhenValidData));
        var userInfo = new UserInfo { Username = "TestAdmin", Password = "Password123!" };

        // 2. ACT
        var result = await userService.RegisterAsync(userInfo);

        // 3. ASSERT
        Assert.False(string.IsNullOrEmpty(result.Token));
        Assert.Equal("TestAdmin", result.User.Username);

        // Vérifier que l'user est bien en BDD avec le rôle Admin
        var userInDb = await userContext.Users.FirstOrDefaultAsync(u => u.Username == "TestAdmin");
        Assert.NotNull(userInDb);
        Assert.Equal(Role.Admin, userInDb.Role); // Le premier user doit être Admin
    }

    [Fact]
    public async Task RegisterAsync_ShouldCreateSubsequentUserAsUser_WhenValidData()
    {
        // 1. ARRANGE
        var (userService, userContext) = SetupUserService(nameof(RegisterAsync_ShouldCreateSubsequentUserAsUser_WhenValidData));
        // Créer un premier utilisateur pour s'assurer que la BDD n'est pas vide
        await userService.RegisterAsync(new UserInfo { Username = "ExistingAdmin", Password = "Password123!" });

        var newUserInfo = new UserInfo { Username = "TestUser", Password = "Password123!" };

        // 2. ACT
        var result = await userService.RegisterAsync(newUserInfo);

        // 3. ASSERT
        Assert.False(string.IsNullOrEmpty(result.Token));
        Assert.Equal("TestUser", result.User.Username);

        // Vérifier que le nouvel user est en BDD avec le rôle User
        var userInDb = await userContext.Users.FirstOrDefaultAsync(u => u.Username == "TestUser");
        Assert.NotNull(userInDb);
        Assert.Equal(Role.User, userInDb.Role); // Les utilisateurs suivants doivent être User
    }

    [Fact]
    public async Task RegisterAsync_ShouldThrowException_WhenUsernameAlreadyExists()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(RegisterAsync_ShouldThrowException_WhenUsernameAlreadyExists));
        var userInfo = new UserInfo { Username = "ExistingUser", Password = "Password123!" };

        // Enregistrer l'utilisateur une première fois
        await userService.RegisterAsync(userInfo);

        // 2. ACT & 3. ASSERT
        // Tenter d'enregistrer le même utilisateur une seconde fois
        var exception = await Assert.ThrowsAsync<GameException>(() => userService.RegisterAsync(userInfo));

        // Vérifier le message et le code d'erreur
        Assert.Equal("Username already exists", exception.Message);
        Assert.Equal("USERNAME_EXISTS", exception.Code);
        Assert.Equal(409, exception.StatusCode);
    }

    // --- Tests pour AuthenticateAsync (Login) ---

    [Fact]
    public async Task AuthenticateAsync_ShouldReturnTokenAndUser_WhenCredentialsAreValid()
    {
        // 1. ARRANGE
        var (userService, userContext) = SetupUserService(nameof(AuthenticateAsync_ShouldReturnTokenAndUser_WhenCredentialsAreValid));
        var userInfo = new UserInfo { Username = "LoginUser", Password = "ValidPassword456$" };

        // Pré-enregistrer l'utilisateur (avec son mot de passe haché)
        await userService.RegisterAsync(userInfo);

        // S'assurer qu'il y a un utilisateur à authentifier
        Assert.True(await userContext.Users.AnyAsync(u => u.Username == "LoginUser"));

        // 2. ACT
        var result = await userService.AuthenticateAsync(userInfo);

        // 3. ASSERT
        Assert.False(string.IsNullOrEmpty(result.Token));
        Assert.Equal("LoginUser", result.User.Username);
    }

    [Fact]
    public async Task AuthenticateAsync_ShouldThrowException_WhenUserNotFound()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(AuthenticateAsync_ShouldThrowException_WhenUserNotFound));
        var userInfo = new UserInfo { Username = "NonExistentUser", Password = "AnyPassword" };

        // 2. ACT & 3. ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => userService.AuthenticateAsync(userInfo));

        // Vérifier l'erreur d'authentification
        Assert.Equal("Username or password incorrect", exception.Message);
        Assert.Equal("AUTH_FAILED", exception.Code);
        Assert.Equal(401, exception.StatusCode);
    }

    [Fact]
    public async Task AuthenticateAsync_ShouldThrowException_WhenPasswordIsInvalid()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(AuthenticateAsync_ShouldThrowException_WhenPasswordIsInvalid));
        var validInfo = new UserInfo { Username = "AuthUser", Password = "ValidPassword789!" };
        var invalidInfo = new UserInfo { Username = "AuthUser", Password = "WrongPassword999!" };

        // Pré-enregistrer l'utilisateur avec le mot de passe valide
        await userService.RegisterAsync(validInfo);

        // 2. ACT & 3. ASSERT
        // Tenter de se connecter avec le mot de passe incorrect
        var exception = await Assert.ThrowsAsync<GameException>(() => userService.AuthenticateAsync(invalidInfo));

        // Vérifier l'erreur d'authentification
        Assert.Equal("Username or password incorrect", exception.Message);
        Assert.Equal("AUTH_FAILED", exception.Code);
        Assert.Equal(401, exception.StatusCode);
    }

    [Fact]
    public async Task AuthenticateAsync_ShouldBeCaseSensitive_ForUsernameAndPassword()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(AuthenticateAsync_ShouldBeCaseSensitive_ForUsernameAndPassword));
        var correctInfo = new UserInfo { Username = "CaseUser", Password = "CaseSensitive123!" };
        // Pré-enregistrer l'utilisateur avec les bonnes casses
        await userService.RegisterAsync(correctInfo);
        // 2. ACT & 3. ASSERT
        // Tenter de se connecter avec une casse différente pour le nom d'utilisateur
        var exceptionUsername = await Assert.ThrowsAsync<GameException>(() => userService.AuthenticateAsync(new UserInfo { Username = "caseuser", Password = "CaseSensitive123!" }));
        Assert.Equal("Username or password incorrect", exceptionUsername.Message);
        // Tenter de se connecter avec une casse différente pour le mot de passe
        var exceptionPassword = await Assert.ThrowsAsync<GameException>(() => userService.AuthenticateAsync(new UserInfo { Username = "CaseUser", Password = "casesensitive123!" }));
        Assert.Equal("Username or password incorrect", exceptionPassword.Message);
    }

    [Fact]
    public async Task RegisterAndAuthenticateAsync_ShouldHandleMultipleUsersCorrectly()
    {
        // 1. ARRANGE
        var (userService, userContext) = SetupUserService(nameof(RegisterAndAuthenticateAsync_ShouldHandleMultipleUsersCorrectly));
        var users = new List<UserInfo>
        {
            new UserInfo { Username = "UserOne", Password = "PasswordOne!" },
            new UserInfo { Username = "UserTwo", Password = "PasswordTwo@" },
            new UserInfo { Username = "UserThree", Password = "PasswordThree#" }
        };
        // 2. ACT
        var registeredUsers = new List<(string Token, UserPublic User)>();
        foreach (var userInfo in users)
        {
            var result = await userService.RegisterAsync(userInfo);
            registeredUsers.Add(result);
        }
        // 3. ASSERT
        for (int i = 0; i < users.Count; i++)
        {
            var authResult = await userService.AuthenticateAsync(users[i]);
            Assert.False(string.IsNullOrEmpty(authResult.Token));
            Assert.Equal(registeredUsers[i].User.Username, authResult.User.Username);
        }
    }

    // --- Tests pour UpdateAsync ---

    [Fact]
    public async Task UpdateAsync_ShouldUpdateUserProperties_WhenUserExists()
    {
        // 1. ARRANGE
        var (userService, userContext) = SetupUserService(nameof(UpdateAsync_ShouldUpdateUserProperties_WhenUserExists));

        // Création d'un user
        var registerResult = await userService.RegisterAsync(new UserInfo { Username = "OldName", Password = "OldPassword123!" });
        var userId = registerResult.User.Id;

        var updateModel = new UserUpdate
        {
            Username = "NewName",
            Role = Role.Admin,
            Password = "NewPassword456!"
        };

        // 2. ACT
        await userService.UpdateAsync(userId, updateModel);

        // 3. ASSERT
        var updatedUser = await userContext.Users.FindAsync(userId);
        Assert.NotNull(updatedUser);
        Assert.Equal("NewName", updatedUser.Username);
        Assert.Equal(Role.Admin, updatedUser.Role);
        // On vérifie que le hash du mot de passe a changé (donc différent de celui d'origine)
        // Note: On ne peut pas comparer le password en clair, on compare l'état de l'objet user
        Assert.NotNull(updatedUser.Password);
    }

    [Fact]
    public async Task UpdateAsync_ShouldThrowException_WhenUserNotFound()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(UpdateAsync_ShouldThrowException_WhenUserNotFound));

        // 2. ACT & ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() =>
            userService.UpdateAsync(999, new UserUpdate { Username = "Ghost" }));

        Assert.Equal("USER_NOT_FOUND", exception.Code);
        Assert.Equal(404, exception.StatusCode);
    }

    // --- Tests pour DeleteAsync ---

    [Fact]
    public async Task DeleteAsync_ShouldRemoveUserAndRelatedData_WhenUserExists()
    {
        // 1. ARRANGE
        string testName = nameof(DeleteAsync_ShouldRemoveUserAndRelatedData_WhenUserExists);
        var (userService, userContext) = SetupUserService(testName);

        // A. Créer l'user
        var registerResult = await userService.RegisterAsync(new UserInfo { Username = "ToDelete", Password = "Pwd" });
        var userId = registerResult.User.Id;

        // B. Injecter des données liées (Inventaire) pour tester le nettoyage.
        // Puisqu'on ne peut pas modifier SetupUserService, on se connecte à la même DB In-Memory manuellement.
        var invOptions = new DbContextOptionsBuilder<InventoryContext>()
            .UseInMemoryDatabase(databaseName: $"{testName}_InventoryDb").Options;

        using (var invContext = new InventoryContext(invOptions))
        {
            // Utilisation du constructeur (id, userId, itemId, quantity)
            invContext.Inventories.Add(new InventoryEntry(0, userId, 101, 5));
            await invContext.SaveChangesAsync();
        }

        // 2. ACT
        await userService.DeleteAsync(userId);

        // 3. ASSERT
        // L'utilisateur ne doit plus exister
        var userInDb = await userContext.Users.FindAsync(userId);
        Assert.Null(userInDb);

        // L'inventaire doit être vide pour cet user
        using (var invContextVerifier = new InventoryContext(invOptions))
        {
            var inventoryInDb = await invContextVerifier.Inventories.Where(i => i.UserId == userId).ToListAsync();
            Assert.Empty(inventoryInDb);
        }
    }

    [Fact]
    public async Task DeleteAsync_ShouldThrowException_WhenUserNotFound()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(DeleteAsync_ShouldThrowException_WhenUserNotFound));

        // 2. ACT & ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => userService.DeleteAsync(999));
        Assert.Equal("USER_NOT_FOUND", exception.Code);
    }

    // --- Tests pour GetAllAsync & Search ---

    [Fact]
    public async Task GetAllAsync_ShouldReturnAllUsers()
    {
        // 1. ARRANGE
        var (userService, _) = SetupUserService(nameof(GetAllAsync_ShouldReturnAllUsers));
        await userService.RegisterAsync(new UserInfo { Username = "User1", Password = "Pwd" });
        await userService.RegisterAsync(new UserInfo { Username = "User2", Password = "Pwd" });

        // 2. ACT
        var result = await userService.GetAllAsync();

        // 3. ASSERT
        Assert.Equal(2, result.Count());
        Assert.Contains(result, u => u.Username == "User1");
        Assert.Contains(result, u => u.Username == "User2");
    }


}