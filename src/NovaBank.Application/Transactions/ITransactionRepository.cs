using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

public interface ITransactionRepository
{
    // IUnitOfWorkTransaction.CommitAsync çağrılınca yazılır.
    void Add(AccountTransaction transaction);

    // En yeni hareket önce gelir.
    Task<IReadOnlyList<AccountTransaction>> ListAsync(
        Guid accountId, int skip, int take, TransactionFilter filter, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, TransactionFilter filter, CancellationToken cancellationToken);

    // Belirtilen UTC zamanından itibaren hesaptan çıkan (çekme + giden havale) toplam tutar.
    Task<decimal> SumOutgoingSinceAsync(Guid accountId, DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}
