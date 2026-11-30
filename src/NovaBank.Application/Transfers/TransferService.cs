using NovaBank.Application.Accounts;
using NovaBank.Application.Common;
using NovaBank.Application.Transactions;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transfers;

public sealed class TransferService(
    IAccountRepository accounts,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork,
    IdempotencyGuard idempotency,
    TimeProvider timeProvider)
{
    // Gönderenin hareketini döner.
    public async Task<IdempotentResult<TransactionDto>> TransferAsync(
        Guid fromAccountId, string idempotencyKey, TransferRequest request, CancellationToken cancellationToken)
    {
        var toIban = Iban.Parse(TransferRequest.NormalizeIban(request.ToIban));
        var description = Account.NormalizeDescription(request.Description);
        var requestHash = IdempotencyGuard.Hash(
            "transfer", fromAccountId, toIban.Value, IdempotencyGuard.FormatAmount(request.Amount), description);

        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        if (await idempotency.ClaimAsync<TransactionDto>(idempotencyKey, requestHash, cancellationToken) is { } replay)
        {
            return replay;
        }

        var recipientId = (await accounts.FindByIbanAsync(toIban, cancellationToken))?.Id;
        var (from, to) = await LockAsync(fromAccountId, recipientId, cancellationToken);

        if (from.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        if (to.Status == AccountStatus.Closed)
        {
            throw TransferErrors.RecipientClosed();
        }

        if (from.Currency != to.Currency)
        {
            throw TransferErrors.CurrencyMismatch();
        }

        var result = from.TransferTo(to, request.Amount, description, timeProvider.GetUtcNowInMicroseconds());

        switch (result.Status)
        {
            case TransferStatus.InsufficientBalance:
                throw AccountErrors.InsufficientBalance();
            case TransferStatus.MaxBalanceExceeded:
                throw TransferErrors.RecipientMaxBalanceExceeded();
        }

        // İki bakiye, iki hareket ve idempotency cevabı birlikte yazılır.
        transactions.Add(result.Outgoing!);
        transactions.Add(result.Incoming!);
        var response = TransactionDto.From(result.Outgoing!);
        await idempotency.CompleteAsync(idempotencyKey, response, cancellationToken);
        await work.CommitAsync(cancellationToken);

        return new IdempotentResult<TransactionDto>(response, Replayed: false);
    }

    // İki hesap her zaman Id sırasıyla kilitlenir. A->B ve B->A havaleleri aynı anda gelse bile
    // ikisi de önce aynı satırı bekler; birbirini sonsuza kadar bekleyen (deadlock) iki işlem oluşmaz.
    private async Task<(Account From, Account To)> LockAsync(
        Guid fromId, Guid? toId, CancellationToken cancellationToken)
    {
        if (toId is null)
        {
            // Alıcı yoksa yine de önce gönderenin varlığı bildirilir (404 7557 önceliklidir).
            _ = await accounts.FindAsync(fromId, cancellationToken) ?? throw AccountErrors.NotFound();
            throw TransferErrors.RecipientNotFound();
        }

        if (toId == fromId)
        {
            throw TransferErrors.SameAccount();
        }

        var firstId = fromId.CompareTo(toId.Value) < 0 ? fromId : toId.Value;
        var secondId = firstId == fromId ? toId.Value : fromId;

        var first = await accounts.FindForUpdateAsync(firstId, cancellationToken);
        var second = await accounts.FindForUpdateAsync(secondId, cancellationToken);

        var from = (firstId == fromId ? first : second) ?? throw AccountErrors.NotFound();
        var to = (firstId == fromId ? second : first) ?? throw TransferErrors.RecipientNotFound();

        return (from, to);
    }
}
