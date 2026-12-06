using Microsoft.EntityFrameworkCore;
using NovaBank.Application.Common;

namespace NovaBank.Infrastructure.Persistence;

public sealed class IdempotencyStore(NovaBankDbContext context) : IIdempotencyStore
{
    public async Task<bool> TryClaimAsync(
        string key, string requestHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        EnsureTransaction();

        // Aynı anahtar başka bir işlemde yeni eklendiyse PostgreSQL o işlem bitene kadar bekletir:
        // onaylanırsa 0 satır eklenir, geri alınırsa bu satır eklenir.
        var inserted = await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO idempotency_keys (key, request_hash, created_at)
            VALUES ({key}, {requestHash}, {now})
            ON CONFLICT (key) DO NOTHING
            """,
            cancellationToken);

        return inserted == 1;
    }

    public async Task<IdempotencyEntry> GetAsync(string key, CancellationToken cancellationToken)
    {
        EnsureTransaction();

        return await context.IdempotencyRecords
            .AsNoTracking()
            .Where(x => x.Key == key)
            .Select(x => new IdempotencyEntry(x.RequestHash, x.ResponseJson))
            .SingleAsync(cancellationToken);
    }

    public async Task CompleteAsync(string key, string responseJson, CancellationToken cancellationToken)
    {
        EnsureTransaction();

        await context.Database.ExecuteSqlAsync(
            $"UPDATE idempotency_keys SET response_json = {responseJson} WHERE key = {key}",
            cancellationToken);
    }

    public Task<int> DeleteExpiredAsync(DateTimeOffset olderThan, CancellationToken cancellationToken) =>
        context.IdempotencyRecords
            .Where(x => x.CreatedAt < olderThan)
            .ExecuteDeleteAsync(cancellationToken);

    private void EnsureTransaction()
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Idempotency kayıtları için önce IUnitOfWork.BeginAsync çağrılmalıdır.");
        }
    }
}
