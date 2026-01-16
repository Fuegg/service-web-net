using Xunit;
using Moq;
using Microsoft.EntityFrameworkCore;
using GameServerApi.Services;
using GameServerApi.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GameServerApi.Tests;

public class PassiveIncomeServiceTests
{
    private readonly Mock<IServiceProvider> _serviceProviderMock;
    private readonly Mock<IServiceScopeFactory> _serviceScopeFactoryMock;
    private readonly Mock<IServiceScope> _serviceScopeMock;
    private readonly Mock<ILogger<PassiveIncomeService>> _loggerMock;

    public PassiveIncomeServiceTests()
    {
        _serviceProviderMock = new Mock<IServiceProvider>();
        _serviceScopeFactoryMock = new Mock<IServiceScopeFactory>();
        _serviceScopeMock = new Mock<IServiceScope>();
        _loggerMock = new Mock<ILogger<PassiveIncomeService>>();

        // Configuration de la chaîne de scopes
        _serviceProviderMock
            .Setup(x => x.GetService(typeof(IServiceScopeFactory)))
            .Returns(_serviceScopeFactoryMock.Object);

        _serviceScopeFactoryMock
            .Setup(x => x.CreateScope())
            .Returns(_serviceScopeMock.Object);

        _serviceScopeMock
            .Setup(x => x.ServiceProvider)
            .Returns(_serviceProviderMock.Object);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldIncrementCounts_WhenRunning()
    {
        // Setup BDD In-Memory
        var options = new DbContextOptionsBuilder<ProgressionContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        var dbContext = new ProgressionContext(options);

        dbContext.Progressions.Add(new Progression { UserId = 1, Count = 10 });
        dbContext.Progressions.Add(new Progression { UserId = 2, Count = 50 });
        await dbContext.SaveChangesAsync();

        _serviceProviderMock
            .Setup(x => x.GetService(typeof(ProgressionContext)))
            .Returns(dbContext);

        var service = new PassiveIncomeService(_loggerMock.Object, _serviceProviderMock.Object);
        var cts = new CancellationTokenSource();

        // Démarrage du service
        var task = service.StartAsync(cts.Token);

        // Attente courte pour laisser la boucle s'exécuter une fois
        await Task.Delay(100);
        cts.Cancel();

        try { await task; } catch (TaskCanceledException) { }

        // Assertions
        var user1 = await dbContext.Progressions.FindAsync(1);
        Assert.Equal(11, user1.Count);

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Revenu passif distribué")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception, string>>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldLogError_WhenExceptionOccurs()
    {
        // Simulation d'une erreur lors de la création du scope
        _serviceScopeFactoryMock
            .Setup(x => x.CreateScope())
            .Throws(new Exception("Erreur simulée"));

        var service = new PassiveIncomeService(_loggerMock.Object, _serviceProviderMock.Object);
        var cts = new CancellationTokenSource();

        var task = service.StartAsync(cts.Token);

        await Task.Delay(50);
        cts.Cancel();

        try { await task; } catch (TaskCanceledException) { } catch (Exception) { }

        // Vérification du log d'erreur
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString().Contains("Erreur lors de la distribution")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()),
            Times.AtLeastOnce);
    }
}