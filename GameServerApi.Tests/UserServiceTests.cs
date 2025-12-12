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
}