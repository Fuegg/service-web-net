using GameServerApi.Exceptions;
using GameServerApi.Hubs;
using GameServerApi.Models;
using GameServerApi.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace GameServerApi.Tests;

public class GameServiceTests
{
    // --- Configuration (Setup) ---

    private (GameService Service, ProgressionContext ProgressionDb, InventoryContext InventoryDb, ItemContext ItemDb) SetupTestServices(string dbName)
    {
        // 1. Options In-Memory
        var progOptions = new DbContextOptionsBuilder<ProgressionContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Progression")
            .Options;
        var invOptions = new DbContextOptionsBuilder<InventoryContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Inventory")
            .Options;
        var itemOptions = new DbContextOptionsBuilder<ItemContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Item")
            .Options;
        var userOptions = new DbContextOptionsBuilder<UserContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_User")
            .Options;

        // 2. Instanciation des contextes
        var progressionDb = new ProgressionContext(progOptions);
        var inventoryDb = new InventoryContext(invOptions);
        var itemDb = new ItemContext(itemOptions);
        var userDb = new UserContext(userOptions);

        // 3. Création des Mocks (CORRECTION SIGNALR ICI)
        var logger = NullLogger<GameService>.Instance;
        
        // Configuration complète du Mock SignalR pour éviter NullReferenceException
        var mockHub = new Mock<IHubContext<ChatHub>>();
        var mockClients = new Mock<IHubClients>();
        var mockClientProxy = new Mock<IClientProxy>();

        mockHub.Setup(x => x.Clients).Returns(mockClients.Object);
        mockClients.Setup(x => x.All).Returns(mockClientProxy.Object);

        // 4. Création du service
        var service = new GameService(
            progressionDb, 
            inventoryDb, 
            itemDb, 
            userDb,
            logger,
            mockHub.Object
        );

        return (service, progressionDb, inventoryDb, itemDb);
    }

    // --- Tests pour ClickAsync ---

    [Fact]
    public async Task ClickAsync_ShouldIncreaseCountAndBestScore_WhenUserExists()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(ClickAsync_ShouldIncreaseCountAndBestScore_WhenUserExists));

        // Setup : Multiplier 2, BonusItems 5. Formule : 2 * 5 + 2 = 12 points par clic.
        await progDb.Progressions.AddAsync(new Progression
        {
            UserId = 1,
            Count = 0,
            Multiplier = 2,
            TotalClickValue = 5,
            BestScore = 0
        });
        await progDb.SaveChangesAsync();

        // ACT
        var result = await service.ClickAsync(1);

        // ASSERT
        Assert.Equal(12, result.Count); // 0 + 12
        Assert.Equal(2, result.Multiplier);

        var dbEntry = await progDb.Progressions.FirstAsync(p => p.UserId == 1);
        Assert.Equal(12, dbEntry.Count);
        Assert.Equal(12, dbEntry.BestScore); // BestScore mis à jour
    }

    [Fact]
    public async Task ClickAsync_ShouldThrowException_WhenUserNotFound()
    {
        // ARRANGE
        var (service, _, _, _) = SetupTestServices(nameof(ClickAsync_ShouldThrowException_WhenUserNotFound));

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.ClickAsync(99));
        Assert.Equal("NO_PROGRESSION", ex.Code);
        Assert.Equal(400, ex.StatusCode);
    }

    // --- Tests pour GetProgressionAsync ---

    [Fact]
    public async Task GetProgressionAsync_ShouldReturnData_WhenUserExists()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(GetProgressionAsync_ShouldReturnData_WhenUserExists));
        await progDb.Progressions.AddAsync(new Progression { UserId = 1, Count = 100 });
        await progDb.SaveChangesAsync();

        // ACT
        var result = await service.GetProgressionAsync(1);

        // ASSERT
        Assert.NotNull(result);
        Assert.Equal(100, result.Count);
    }

    [Fact]
    public async Task GetProgressionAsync_ShouldThrowException_WhenUserNotFound()
    {
        // ARRANGE
        var (service, _, _, _) = SetupTestServices(nameof(GetProgressionAsync_ShouldThrowException_WhenUserNotFound));

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.GetProgressionAsync(99));
        Assert.Equal("NO_PROGRESSION", ex.Code);
    }

    // --- Tests pour InitializeAsync ---

    [Fact]
    public async Task InitializeAsync_ShouldCreateNewProgression_WhenNoneExists()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(InitializeAsync_ShouldCreateNewProgression_WhenNoneExists));

        // ACT
        var result = await service.InitializeAsync(1);

        // ASSERT
        Assert.Equal(1, result.UserId);
        Assert.Equal(0, result.Count);
        Assert.Equal(1, result.Multiplier);

        // Vérification BDD
        var exists = await progDb.Progressions.AnyAsync(p => p.UserId == 1);
        Assert.True(exists);
    }

    [Fact]
    public async Task InitializeAsync_ShouldThrowException_WhenProgressionAlreadyExists()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(InitializeAsync_ShouldThrowException_WhenProgressionAlreadyExists));
        await progDb.Progressions.AddAsync(new Progression { UserId = 1 });
        await progDb.SaveChangesAsync();

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.InitializeAsync(1));
        Assert.Equal("PROGRESSION_EXISTS", ex.Code);
        Assert.Equal(400, ex.StatusCode);
    }

    // --- Tests pour GetResetCostAsync ---

    [Fact]
    public async Task GetResetCostAsync_ShouldCalculateCorrectly()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(GetResetCostAsync_ShouldCalculateCorrectly));

        // Multiplicateur 3. Formule : ceil(100 * 1.5^(3-1)) = ceil(100 * 2.25) = 225
        await progDb.Progressions.AddAsync(new Progression { UserId = 1, Multiplier = 3 });
        await progDb.SaveChangesAsync();

        // ACT
        var cost = await service.GetResetCostAsync(1);

        // ASSERT
        Assert.Equal(225, cost);
    }

    [Fact]
    public async Task GetResetCostAsync_ShouldThrowException_WhenUserNotFound()
    {
        // ARRANGE
        var (service, _, _, _) = SetupTestServices(nameof(GetResetCostAsync_ShouldThrowException_WhenUserNotFound));

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.GetResetCostAsync(99));
        Assert.Equal("NO_PROGRESSION", ex.Code);
    }

    // --- Tests pour ResetAsync ---

    [Fact]
    public async Task ResetAsync_ShouldResetProgressionAndClearInventory_WhenEnoughClicks()
    {
        // ARRANGE
        var (service, progDb, invDb, _) = SetupTestServices(nameof(ResetAsync_ShouldResetProgressionAndClearInventory_WhenEnoughClicks));

        // Cout pour Multiplier 1 (1.5^(1-1) = 1) -> 100 * 1 = 100.
        // On donne 150 Count à l'user (suffisant).
        await progDb.Progressions.AddAsync(new Progression
        {
            UserId = 1,
            Count = 150,
            Multiplier = 1,
            TotalClickValue = 50
        });

        // Utilisation du constructeur (Id, UserId, ItemId, Quantity) au lieu des accolades
        await invDb.Inventories.AddAsync(new InventoryEntry(0, 1, 10, 5));
        await invDb.Inventories.AddAsync(new InventoryEntry(0, 2, 10, 1));

        await progDb.SaveChangesAsync();
        await invDb.SaveChangesAsync();

        // ACT
        var result = await service.ResetAsync(1);

        // ASSERT
        // 1. Vérification Progression
        Assert.Equal(0, result.Count);
        Assert.Equal(2, result.Multiplier);
        Assert.Equal(0, result.TotalClickValue);

        var dbProg = await progDb.Progressions.FirstAsync(p => p.UserId == 1);
        Assert.Equal(2, dbProg.Multiplier);

        // 2. Vérification Inventaire
        var userInventory = await invDb.Inventories.Where(i => i.UserId == 1).ToListAsync();
        var otherUserInventory = await invDb.Inventories.Where(i => i.UserId == 2).ToListAsync();

        Assert.Empty(userInventory);
        Assert.Single(otherUserInventory);
    }

    [Fact]
    public async Task ResetAsync_ShouldThrowException_WhenNotEnoughClicks()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(ResetAsync_ShouldThrowException_WhenNotEnoughClicks));

        // Cout est 100. User a seulement 50.
        await progDb.Progressions.AddAsync(new Progression { UserId = 1, Count = 50, Multiplier = 1 });
        await progDb.SaveChangesAsync();

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.ResetAsync(1));
        Assert.Equal("INSUFFICIENT_CLICKS", ex.Code); //
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task ResetAsync_ShouldThrowException_WhenUserNotFound()
    {
        // ARRANGE
        var (service, _, _, _) = SetupTestServices(nameof(ResetAsync_ShouldThrowException_WhenUserNotFound));

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.ResetAsync(99));
        Assert.Equal("NO_PROGRESSION", ex.Code);
    }

    // --- Tests pour GetBestScoreAsync ---

    [Fact]
    public async Task GetBestScoreAsync_ShouldReturnHighestScore()
    {
        // ARRANGE
        var (service, progDb, _, _) = SetupTestServices(nameof(GetBestScoreAsync_ShouldReturnHighestScore));

        await progDb.Progressions.AddRangeAsync(
            new Progression { UserId = 1, BestScore = 100 },
            new Progression { UserId = 2, BestScore = 500 }, // Le meilleur
            new Progression { UserId = 3, BestScore = 50 }
        );
        await progDb.SaveChangesAsync();

        // ACT
        var result = await service.GetBestScoreAsync();

        // ASSERT
        Assert.Equal(2, result.UserId);
        Assert.Equal(500, result.BestScore);
    }

    [Fact]
    public async Task GetBestScoreAsync_ShouldThrowException_WhenNoData()
    {
        // ARRANGE
        var (service, _, _, _) = SetupTestServices(nameof(GetBestScoreAsync_ShouldThrowException_WhenNoData));
        // Base vide

        // ACT & ASSERT
        var ex = await Assert.ThrowsAsync<GameException>(() => service.GetBestScoreAsync());
        Assert.Equal("NO_PROGRESSIONS", ex.Code); //
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task ResetAsync_ShouldLogDebug_WhenInventoryIsAlreadyEmpty()
    {
        // 1. ARRANGE : On utilise un nom unique pour avoir une BDD vierge
        var (service, progDb, invDb, _) = SetupTestServices(nameof(ResetAsync_ShouldLogDebug_WhenInventoryIsAlreadyEmpty));

        // On ajoute une progression valide (Assez de clicks pour reset)
        await progDb.Progressions.AddAsync(new Progression
        {
            UserId = 1,
            Count = 500,     // Supérieur au coût
            Multiplier = 1,
            TotalClickValue = 10
        });
        await progDb.SaveChangesAsync();

        // IMPORTANT : On n'ajoute RIEN dans invDb (Inventaire vide)

        // 2. ACT
        var result = await service.ResetAsync(1);

        // 3. ASSERT
        Assert.Equal(0, result.Count); // Le reset a bien fonctionné
        Assert.Equal(2, result.Multiplier);

        // Vérifie que l'inventaire est toujours vide (on est passé dans le else)
        var items = await invDb.Inventories.Where(i => i.UserId == 1).ToListAsync();
        Assert.Empty(items);
    }

    [Fact]
    public async Task ResetAsync_ShouldUseUnknownName_WhenUserRecordIsMissing()
    {
        // 1. ARRANGE : Configuration manuelle pour contrôler le Mock SignalR
        var dbName = nameof(ResetAsync_ShouldUseUnknownName_WhenUserRecordIsMissing);

        // Options des BDD
        var progOpt = new DbContextOptionsBuilder<ProgressionContext>().UseInMemoryDatabase($"{dbName}_Prog").Options;
        var invOpt = new DbContextOptionsBuilder<InventoryContext>().UseInMemoryDatabase($"{dbName}_Inv").Options;
        var itemOpt = new DbContextOptionsBuilder<ItemContext>().UseInMemoryDatabase($"{dbName}_Item").Options;
        var userOpt = new DbContextOptionsBuilder<UserContext>().UseInMemoryDatabase($"{dbName}_User").Options;

        // Instanciation
        var progDb = new ProgressionContext(progOpt);
        var invDb = new InventoryContext(invOpt);
        var itemDb = new ItemContext(itemOpt);
        var userDb = new UserContext(userOpt); // Ce contexte restera VIDE (Pas de User)

        // Création des Mocks pour SignalR
        var mockHub = new Mock<IHubContext<ChatHub>>();
        var mockClients = new Mock<IHubClients>();
        var mockClientProxy = new Mock<IClientProxy>();

        // Chaînage : Hub -> Clients -> All -> SendAsync
        mockHub.Setup(x => x.Clients).Returns(mockClients.Object);
        mockClients.Setup(x => x.All).Returns(mockClientProxy.Object);

        // Création du service
        var service = new GameService(progDb, invDb, itemDb, userDb, NullLogger<GameService>.Instance, mockHub.Object);

        // Données : Juste la progression
        progDb.Progressions.Add(new Progression { UserId = 99, Count = 1000, Multiplier = 1 });
        await progDb.SaveChangesAsync();

        // 2. ACT
        await service.ResetAsync(99);

        // 3. ASSERT
        mockClientProxy.Verify(
            client => client.SendCoreAsync(
                "ReceiveMessage",
                It.Is<object[]>(args => args.Length == 2 && args[1] != null && args[1].GetType() == typeof(string) && ((string)args[1]).Contains("Unknown")),
                default),
            Times.Once);
    }
}