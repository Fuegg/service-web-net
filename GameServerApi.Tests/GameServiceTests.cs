using Xunit;
using Microsoft.EntityFrameworkCore;
using GameServerApi.Services;
using GameServerApi.Models;
using GameServerApi.Exceptions;
using System;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace GameServerApi.Tests;

public class GameServiceTests
{
    // --- Configuration (Setup) ---

    private (GameService Service, ProgressionContext ProgressionDb, InventoryContext InventoryDb, ItemContext ItemDb) SetupTestServices(string dbName)
    {
        // 1. Options In-Memory avec noms uniques pour éviter les conflits entre tests
        var progOptions = new DbContextOptionsBuilder<ProgressionContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Progression")
            .Options;
        var invOptions = new DbContextOptionsBuilder<InventoryContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Inventory")
            .Options;
        var itemOptions = new DbContextOptionsBuilder<ItemContext>()
            .UseInMemoryDatabase(databaseName: $"{dbName}_Item")
            .Options;

        // 2. Instanciation des contextes
        var progressionDb = new ProgressionContext(progOptions);
        var inventoryDb = new InventoryContext(invOptions);
        var itemDb = new ItemContext(itemOptions);

        // 3. Création du service
        var service = new GameService(progressionDb, inventoryDb, itemDb);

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
        Assert.Equal(404, ex.StatusCode);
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
}