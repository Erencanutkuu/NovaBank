using Microsoft.Extensions.Options;
using NovaBank.Application.Common;

namespace NovaBank.Api.Background;

public sealed class IdempotencyCleanupOptions
{
    public const string SectionName = "Idempotency";

    public bool Enabled { get; set; } = true;
    public int RetentionHours { get; set; } = 24;
    public int CleanupIntervalMinutes { get; set; } = 60;
}

// Saklama süresi dolan idempotency_keys satırlarını belirli aralıklarla temizler.
public sealed class IdempotencyCleanupService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<IdempotencyCleanupOptions> options,
    ILogger<IdempotencyCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.CleanupIntervalMinutes));
        using var timer = new PeriodicTimer(interval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Idempotency kayıtları temizlenirken hata oluştu.");
            }
        }
    }

    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        var retention = TimeSpan.FromHours(Math.Max(1, options.Value.RetentionHours));
        var cutoff = timeProvider.GetUtcNow() - retention;

        using var scope = scopeFactory.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
        var deleted = await store.DeleteExpiredAsync(cutoff, cancellationToken);

        if (deleted > 0)
        {
            logger.LogInformation("Süresi dolan {DeletedCount} idempotency kaydı temizlendi.", deleted);
        }

        return deleted;
    }
}
