using AudioAtlasInfrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AudioAtlasInfrastructure.Database.Seed;

public sealed class SupplementalSeedBackgroundService : BackgroundService
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SupplementalSeedBackgroundService> _logger;

    public SupplementalSeedBackgroundService(IServiceScopeFactory scopeFactory, ILogger<SupplementalSeedBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait for Azure SQL to stabilize after cold start before seeding.
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        // The seeder runs once per startup, so a single transient fault (Azure SQL
        // waking up, a dropped connection) used to mean nothing from the latest
        // seed file reached production until the next restart. It is idempotent,
        // so retrying the whole run is safe.
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                AppDbContext ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                ILogger<DbInitializer> seedLogger = scope.ServiceProvider.GetRequiredService<ILogger<DbInitializer>>();
                await DbInitializer.SeedAdditionalDataAsync(ctx, seedLogger);
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Deliberately swallowed so a seeding fault cannot take the API down —
                // but that means this log line is the ONLY signal. "SeederFailed" is a
                // stable marker to build an alert rule on; this failure previously went
                // unnoticed for days while every genre batch silently lost its
                // relations. See LogDataQualityAsync for the companion signal.
                _logger.LogError(ex,
                    "SeederFailed: supplemental seeder encountered an unhandled error (attempt {Attempt} of {MaxAttempts}). Genre relations may be missing.",
                    attempt, MaxAttempts);
                if (attempt == MaxAttempts) return;
            }

            await Task.Delay(RetryDelay * attempt, stoppingToken);
        }
    }
}
