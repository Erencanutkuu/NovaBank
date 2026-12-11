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
    AccessPolicy access,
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

        // Önce gönderen hesap ve yetki: müşteri başkasının hesabından gönderemez ve o hesap hakkında
        // (alıcı yok, aynı hesap gibi) hiçbir bilgi alamaz. Hesabın sahibi değişmediği için kilit gerekmez.
        var sender = await accounts.FindAsync(fromAccountId, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(sender);

        var recipientId = (await accounts.FindByIbanAsync(toIban, cancellationToken))?.Id;
        var (from, to) = await LockAsync(fromAccountId, recipientId, cancellationToken);

        if (from.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        if (from.Status == AccountStatus.Frozen)
        {
            throw AccountErrors.Frozen();
        }

        if (to.Status == AccountStatus.Closed)
        {
            throw TransferErrors.RecipientClosed();
        }

        if (to.Status == AccountStatus.Frozen)
        {
            throw TransferErrors.RecipientFrozen();
        }

        if (from.Currency != to.Currency)
        {
            throw TransferErrors.CurrencyMismatch();
        }

        var now = timeProvider.GetUtcNowInMicroseconds();
        var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var spentToday = await transactions.SumOutgoingSinceAsync(fromAccountId, dayStart, cancellationToken);
        if (spentToday + request.Amount > from.DailyOutgoingLimit)
        {
            throw AccountErrors.DailyLimitExceeded();
        }

        var result = from.TransferTo(to, request.Amount, description, now);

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
