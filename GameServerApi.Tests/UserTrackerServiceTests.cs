using Xunit;
using GameServerApi.Services;
using System.Threading.Tasks;

namespace GameServerApi.Tests;

public class UserTrackerServiceTests
{
    [Fact]
    public async Task UserConnectedAsync_ShouldIncrementOnlineUsers()
    {
        // 1. ARRANGE
        var service = new UserTrackerService();

        // 2. ACT
        // On connecte un premier utilisateur
        var result = await service.UserConnectedAsync();

        // 3. ASSERT
        Assert.Equal(1, result);
        Assert.Equal(1, service.GetOnlineUsers()); // Vérifie aussi la méthode GetOnlineUsers
    }

    [Fact]
    public async Task UserDisconnectedAsync_ShouldDecrement_WhenUsersAreOnline()
    {
        // 1. ARRANGE
        var service = new UserTrackerService();
        // On simule d'abord une connexion pour avoir compteur = 1
        await service.UserConnectedAsync();

        // 2. ACT
        var result = await service.UserDisconnectedAsync();

        // 3. ASSERT
        Assert.Equal(0, result);
        Assert.Equal(0, service.GetOnlineUsers());
    }

    [Fact]
    public async Task UserDisconnectedAsync_ShouldNotDecrement_WhenCountIsZero()
    {
        // 1. ARRANGE
        var service = new UserTrackerService();
        // Le compteur est à 0 par défaut

        // 2. ACT
        // On tente de déconnecter quelqu'un alors qu'il n'y a personne
        var result = await service.UserDisconnectedAsync();

        // 3. ASSERT
        // Le compteur doit rester à 0, il ne doit pas passer à -1
        Assert.Equal(0, result);
        Assert.Equal(0, service.GetOnlineUsers());
    }

    [Fact]
    public async Task GetOnlineUsers_ShouldReturnCurrentCount()
    {
        // 1. ARRANGE
        var service = new UserTrackerService();
        await service.UserConnectedAsync();
        await service.UserConnectedAsync(); // Compteur = 2

        // 2. ACT
        var count = service.GetOnlineUsers();

        // 3. ASSERT
        Assert.Equal(2, count);
    }
}