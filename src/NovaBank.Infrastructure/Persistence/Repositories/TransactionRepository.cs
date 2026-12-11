using Microsoft.EntityFrameworkCore;
using NovaBank.Application.Transactions;
using NovaBank.Domain.Accounts;
using NovaBank.Infrastructure.Persistence.Configurations;

namespace NovaBank.Infrastructure.Persistence.Repositories;

public sealed class TransactionRepository(NovaBankDbContext context) : ITransactionRepository
{
    public void Add(AccountTransaction transaction) => context.AccountTransactions.Add(transaction);

    public async Task<IReadOnlyList<AccountTransaction>> ListAsync(
        Guid accountId, int skip, int take, TransactionFilter filter, CancellationToken cancellationToken) =>
        await Filter(accountId, filter)
            .AsNoTracking()
            .OrderByDescending(x => EF.Property<long>(x, AccountTransactionConfiguration.SequenceProperty))
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(Guid accountId, TransactionFilter filter, CancellationToken cancellationToken) =>
        Filter(accountId, filter).CountAsync(cancellationToken);

    public async Task<decimal> SumOutgoingSinceAsync(
        Guid accountId, DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        await context.AccountTransactions
            .Where(x => x.AccountId == accountId
                && x.CreatedAt >= sinceUtc
                && (x.Type == AccountTransactionType.Withdrawal || x.Type == AccountTransactionType.TransferOut))
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;

    private IQueryable<AccountTransaction> Filter(Guid accountId, TransactionFilter filter)
    {
        var query = context.AccountTransactions.Where(x => x.AccountId == accountId);

        if (filter.Type is { } type)
        {
            query = query.Where(x => x.Type == type);
        }

        if (filter.From is { } from)
        {
            query = query.Where(x => x.CreatedAt >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(x => x.CreatedAt <= to);
        }

        return query;
    }
}
