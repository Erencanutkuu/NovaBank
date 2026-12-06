using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NovaBank.Api.Background;
using NovaBank.Application.Common;

namespace NovaBank.Api.IntegrationTests;

public sealed class IdempotencyCleanupServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RunOnceAsync_DeletesRecordsOlderThanRetentionWindow()
    {
        var store = new FakeIdempotencyStore { DeletedCount = 7 };
        var services = new ServiceCollection();
        services.AddScoped<IIdempotencyStore>(_ => store);
        await using var provider = services.BuildServiceProvider();

        var service = new IdempotencyCleanupService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new FakeTimeProvider(Now),
            Options.Create(new IdempotencyCleanupOptions { RetentionHours = 24 }),
            NullLogger<IdempotencyCleanupService>.Instance);

        var deleted = await service.RunOnceAsync(CancellationToken.None);

        Assert.Equal(7, deleted);
        Assert.Equal(Now - TimeSpan.FromHours(24), store.LastCutoff);
    }

    private sealed class FakeIdempotencyStore : IIdempotencyStore
    {
        public int DeletedCount { get; set; }
        public DateTimeOffset? LastCutoff { get; private set; }

        public Task<bool> TryClaimAsync(string key, string requestHash, DateTimeOffset now, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<IdempotencyEntry> GetAsync(string key, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task CompleteAsync(string key, string responseJson, CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public Task<int> DeleteExpiredAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
        {
            LastCutoff = olderThan;
            return Task.FromResult(DeletedCount);
        }
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
