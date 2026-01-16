using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using GameServerApi.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace GameServerApi.Services
{
    public class PassiveIncomeService : BackgroundService
    {
        private readonly ILogger<PassiveIncomeService> _logger;
        private readonly IServiceProvider _serviceProvider;

        public PassiveIncomeService(ILogger<PassiveIncomeService> logger, IServiceProvider serviceProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("PassiveIncomeService démarré.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<ProgressionContext>();

                        var allProgressions = await db.Progressions.ToListAsync(stoppingToken);

                        foreach (var progression in allProgressions)
                        {
                            if (progression.Count < int.MaxValue)
                            {
                                progression.Count += 1;
                            }
                        }

                        await db.SaveChangesAsync(stoppingToken);

                        _logger.LogInformation("Revenu passif distribué à {Count} utilisateurs.", allProgressions.Count);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erreur lors de la distribution du revenu passif.");
                }

                // Attendre 30 secondes avant le prochain tick
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }

            _logger.LogInformation("PassiveIncomeService arrêté.");
        }
    }
}
