using Xunit;
using Moq;
using Microsoft.EntityFrameworkCore;
using GameServerApi.Services;
using GameServerApi.Models;
using System.Threading.Tasks;
using System.Net.Http;
using System;
using GameServerApi.Exceptions;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.SignalR;
using GameServerApi.Hubs;           

namespace GameServerApi.Tests;

// Classe de test pour InventoryService
public class InventoryServiceTests
{
    // ID fixes pour les tests
    private const int TestUserId = 1;
    private const int TestItemId = 101;
    private const int ItemPrice = 50;
    private const int ItemClickValue = 5;
    private const int ItemMaxQuantity = 10;
    private const int InitialUserCount = 100;

    // Méthode d'aide pour configurer les dépendances
    private (InventoryService Service, UserContext UserDb, ProgressionContext ProgressionDb, ItemContext ItemDb, InventoryContext InventoryDb) SetupTestServices(string dbName)
    {
        // 1. Configurer les options DbContext In-Memory pour l'isolation
        var userOptions = new DbContextOptionsBuilder<UserContext>().UseInMemoryDatabase(databaseName: $"{dbName}_User").Options;
        var itemOptions = new DbContextOptionsBuilder<ItemContext>().UseInMemoryDatabase(databaseName: $"{dbName}_Item").Options;
        var inventoryOptions = new DbContextOptionsBuilder<InventoryContext>().UseInMemoryDatabase(databaseName: $"{dbName}_Inventory").Options;
        var progressionOptions = new DbContextOptionsBuilder<ProgressionContext>().UseInMemoryDatabase(databaseName: $"{dbName}_Progression").Options;

        // 2. Créer les instances des contextes
        var userDb = new UserContext(userOptions);
        var itemDb = new ItemContext(itemOptions);
        var inventoryDb = new InventoryContext(inventoryOptions);
        var progressionDb = new ProgressionContext(progressionOptions);

        // 3. Créer le Mock pour SignalR (AJOUT)
        var mockHub = new Mock<IHubContext<ChatHub>>();
        var mockClients = new Mock<IHubClients>();
        var mockClientProxy = new Mock<IClientProxy>();

        // Configuration du mock pour que les appels ne plantent pas
        mockHub.Setup(x => x.Clients).Returns(mockClients.Object);
        mockClients.Setup(x => x.All).Returns(mockClientProxy.Object);

        // 4. Créer le service à tester avec TOUS les arguments (NullLogger + MockHub)
        var service = new InventoryService(
            userDb,
            itemDb,
            inventoryDb,
            progressionDb,
            NullLogger<InventoryService>.Instance, // Logger
            mockHub.Object                         // Hub (CORRECTION ICI)
        );

        return (service, userDb, progressionDb, itemDb, inventoryDb);
    }

    // Méthode d'aide pour initialiser les données de base nécessaires pour un achat
    private async Task InitializeDataAsync(UserContext userDb, ProgressionContext progressionDb, ItemContext itemDb, int currentCount, int currentClickValue)
    {
        // 1. Ajouter un utilisateur
        await userDb.Users.AddAsync(new User
        {
            Id = TestUserId,
            Username = "TestUser",
            Password = "hashedpassword",
            Role = Role.User
        });
        await userDb.SaveChangesAsync();

        // 2. Ajouter la progression de l'utilisateur (argent)
        await progressionDb.Progressions.AddAsync(new Progression
        {
            UserId = TestUserId,
            Count = currentCount,
            Multiplier = 0,
            BestScore = 0,
            TotalClickValue = currentClickValue
        });
        await progressionDb.SaveChangesAsync();

        // 3. Ajouter un article
        await itemDb.Items.AddAsync(new Item(TestItemId, "TestItem", ItemPrice, ItemMaxQuantity, ItemClickValue));
        await itemDb.SaveChangesAsync();
    }

    // --- Succès Achat (Nouvel Item) ---
    [Fact]
    public async Task BuyItemAsync_ShouldDebitMoneyAndAddNewItem_WhenUserHasNoItem()
    {
        // 1. ARRANGE
        var (service, userDb, progressionDb, itemDb, inventoryDb) = SetupTestServices(nameof(BuyItemAsync_ShouldDebitMoneyAndAddNewItem_WhenUserHasNoItem));
        await InitializeDataAsync(userDb, progressionDb, itemDb, InitialUserCount, 1);

        var expectedCount = InitialUserCount - ItemPrice;
        var expectedTotalClickValue = 1 + ItemClickValue;

        // 2. ACT
        var inventoryResult = await service.BuyItemAsync(TestUserId, TestItemId);

        // 3. ASSERT - Vérifications de l'inventaire
        Assert.Single(inventoryResult);
        var entry = inventoryResult[0];
        Assert.Equal(TestUserId, entry.UserId);
        Assert.Equal(TestItemId, entry.ItemId);
        Assert.Equal(1, entry.Quantity);

        // 3. ASSERT - Vérifications de la progression
        var updatedProgression = await progressionDb.Progressions.SingleOrDefaultAsync(p => p.UserId == TestUserId);

        Assert.NotNull(updatedProgression);
        Assert.Equal(expectedCount, updatedProgression.Count);
        Assert.Equal(expectedTotalClickValue, updatedProgression.TotalClickValue + 1);
    }

    // --- Succès Achat (Incrémentation Quantité) ---
    [Fact]
    public async Task BuyItemAsync_ShouldDebitMoneyAndIncrementItemQuantity_WhenUserAlreadyHasItem()
    {
        // 1. ARRANGE
        var (service, userDb, progressionDb, itemDb, inventoryDb) = SetupTestServices(nameof(BuyItemAsync_ShouldDebitMoneyAndIncrementItemQuantity_WhenUserAlreadyHasItem));
        await InitializeDataAsync(userDb, progressionDb, itemDb, InitialUserCount, 1);

        await inventoryDb.Inventories.AddAsync(new InventoryEntry(0, TestUserId, TestItemId, 1));
        await inventoryDb.SaveChangesAsync();

        var expectedCount = InitialUserCount - ItemPrice;
        var expectedTotalClickValue = 1 + (ItemClickValue * 2);

        // 2. ACT
        var inventoryResult = await service.BuyItemAsync(TestUserId, TestItemId);

        // 3. ASSERT - Vérifications de l'inventaire
        Assert.Single(inventoryResult);
        var entry = inventoryResult[0];
        Assert.Equal(2, entry.Quantity);

        // 3. ASSERT - Vérifications de la progression
        var updatedProgression = await progressionDb.Progressions.SingleOrDefaultAsync(p => p.UserId == TestUserId);

        Assert.NotNull(updatedProgression);
        Assert.Equal(expectedCount, updatedProgression.Count);
        Assert.Equal(expectedTotalClickValue, updatedProgression.TotalClickValue + 1);
    }

    // --- Échec (Argent Insuffisant) ---
    [Fact]
    public async Task BuyItemAsync_ShouldThrowException_WhenNotEnoughMoney()
    {
        // 1. ARRANGE
        var (service, userDb, progressionDb, itemDb, inventoryDb) = SetupTestServices(nameof(BuyItemAsync_ShouldThrowException_WhenNotEnoughMoney));
        await InitializeDataAsync(userDb, progressionDb, itemDb, currentCount: 10, currentClickValue: 1);

        // 2. ACT & 3. ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => service.BuyItemAsync(TestUserId, TestItemId));

        Assert.Equal("Not enough money", exception.Message);
        Assert.Equal("NOT_ENOUGH_MONEY", exception.Code);
        Assert.Equal(400, exception.StatusCode);

        var progression = await progressionDb.Progressions.SingleOrDefaultAsync(p => p.UserId == TestUserId);
        Assert.NotNull(progression);
        Assert.Equal(10, progression.Count);
        Assert.Empty(await inventoryDb.Inventories.ToListAsync());
    }

    // --- Échec (Inventaire Plein) ---
    [Fact]
    public async Task BuyItemAsync_ShouldThrowException_WhenInventoryFull()
    {
        // 1. ARRANGE
        var (service, userDb, progressionDb, itemDb, inventoryDb) = SetupTestServices(nameof(BuyItemAsync_ShouldThrowException_WhenInventoryFull));
        await InitializeDataAsync(userDb, progressionDb, itemDb, InitialUserCount, 1);

        var item = await itemDb.Items.FindAsync(TestItemId);
        if (item != null)
        {
            var updatedItem = new Item(item.Id, item.Name!, item.Price, 1, item.ClickValue);
            itemDb.Entry(item).State = EntityState.Detached;
            itemDb.Items.Update(updatedItem);
            await itemDb.SaveChangesAsync();
        }

        await inventoryDb.Inventories.AddAsync(new InventoryEntry(0, TestUserId, TestItemId, 1));
        await inventoryDb.SaveChangesAsync();

        // 2. ACT & 3. ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => service.BuyItemAsync(TestUserId, TestItemId));

        Assert.Equal("Inventory full", exception.Message);
        Assert.Equal("INVENTORY_FULL", exception.Code);
        Assert.Equal(400, exception.StatusCode);
    }

    // --- Test de récupération des items ---
    [Fact]
    public async Task GetItemsAsync_ShouldReturnListOfItems_WhenItemsExist()
    {
        // 1. ARRANGE
        var (service, _, _, itemDb, _) = SetupTestServices(nameof(GetItemsAsync_ShouldReturnListOfItems_WhenItemsExist));

        await itemDb.Items.AddRangeAsync(
            new Item(1, "Sword", 100, 1, 10),
            new Item(2, "Shield", 50, 1, 5)
        );
        await itemDb.SaveChangesAsync();

        // 2. ACT
        var result = await service.GetItemsAsync();

        // 3. ASSERT
        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Contains(result, i => i.Name == "Sword");
    }

    // --- Échec (Utilisateur introuvable) ---
    [Fact]
    public async Task BuyItemAsync_ShouldThrowException_WhenUserNotFound()
    {
        // 1. ARRANGE
        var (service, _, _, _, _) = SetupTestServices(nameof(BuyItemAsync_ShouldThrowException_WhenUserNotFound));

        // 2. ACT & 3. ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => service.BuyItemAsync(999, TestItemId));

        Assert.Equal("User not found", exception.Message);
        Assert.Equal("USER_NOT_FOUND", exception.Code);
        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task BuyItemAsync_ShouldThrowException_WhenItemNotFound()
    {
        // 1. ARRANGE
        var (service, userDb, progressionDb, _, _) = SetupTestServices(nameof(BuyItemAsync_ShouldThrowException_WhenItemNotFound));
        await userDb.Users.AddAsync(new User
        {
            Id = TestUserId,
            Username = "TestUser",
            Password = "hashedpassword",
            Role = Role.User
        });
        await userDb.SaveChangesAsync();
        await progressionDb.Progressions.AddAsync(new Progression
        {
            UserId = TestUserId,
            Count = InitialUserCount,
            Multiplier = 0,
            BestScore = 0,
            TotalClickValue = 1
        });
        await progressionDb.SaveChangesAsync();
        // 2. ACT & 3. ASSERT
        var exception = await Assert.ThrowsAsync<GameException>(() => service.BuyItemAsync(TestUserId, 999));
        Assert.Equal("Item not found", exception.Message);
        Assert.Equal("ITEM_NOT_FOUND", exception.Code);
        Assert.Equal(404, exception.StatusCode);
    }
}