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

        var task = service.StartAsync(cts.Token);

        await Task.Delay(100);
        cts.Cancel();

        try { await task; } catch (TaskCanceledException) { }

        var user1 = await dbContext.Progressions.FindAsync(1);
        Assert.Equal(11, user1!.Count); // Utilisation de ! pour ignorer le warning null ici si on est sûr

        // CORRECTION des warnings CS8602 et CS8620 ci-dessous
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Revenu passif distribué")), // v.ToString() peut être null, on force avec ! ou ?.
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), // Ajout du '?' après Exception
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldLogError_WhenExceptionOccurs()
    {
        _serviceScopeFactoryMock
            .Setup(x => x.CreateScope())
            .Throws(new Exception("Erreur simulée"));

        var service = new PassiveIncomeService(_loggerMock.Object, _serviceProviderMock.Object);
        var cts = new CancellationTokenSource();

        var task = service.StartAsync(cts.Token);

        await Task.Delay(50);
        cts.Cancel();

        try { await task; } catch (TaskCanceledException) { } catch (Exception) { }

        // CORRECTION des warnings CS8602 et CS8620 ci-dessous
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Erreur lors de la distribution")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()), // Ajout du '?' après Exception
            Times.AtLeastOnce);
    }
}