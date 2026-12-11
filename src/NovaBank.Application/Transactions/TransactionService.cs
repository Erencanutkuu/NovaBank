using NovaBank.Application.Accounts;
using NovaBank.Application.Common;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

public sealed class TransactionService(
    IAccountRepository accounts,
    ITransactionRepository transactions,
    IUnitOfWork unitOfWork,
    IdempotencyGuard idempotency,
    AccessPolicy access,
    TimeProvider timeProvider)
{
    public Task<IdempotentResult<TransactionDto>> DepositAsync(
        Guid accountId, string idempotencyKey, MoveMoneyRequest request, CancellationToken cancellationToken) =>
        MoveAsync(
            accountId,
            idempotencyKey,
            IdempotencyGuard.Hash("deposit", accountId, IdempotencyGuard.FormatAmount(request.Amount)),
            outgoingAmount: null,
            (account, now) => account.Deposit(request.Amount, now),
            AccountErrors.MaxBalanceExceeded,
            cancellationToken);

    public Task<IdempotentResult<TransactionDto>> WithdrawAsync(
        Guid accountId, string idempotencyKey, MoveMoneyRequest request, CancellationToken cancellationToken) =>
        MoveAsync(
            accountId,
            idempotencyKey,
            IdempotencyGuard.Hash("withdraw", accountId, IdempotencyGuard.FormatAmount(request.Amount)),
            outgoingAmount: request.Amount,
            (account, now) => account.Withdraw(request.Amount, now),
            AccountErrors.InsufficientBalance,
            cancellationToken);

    public async Task<PagedResult<TransactionDto>> ListAsync(
        Guid accountId, ListTransactionsRequest request, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(accountId, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        var filter = request.ToFilter();
        var items = await transactions.ListAsync(
            accountId, request.GetSkip(), request.PageSize, filter, cancellationToken);
        var totalCount = await transactions.CountAsync(accountId, filter, cancellationToken);

        return new PagedResult<TransactionDto>(
            items.Select(TransactionDto.From).ToList(), request.Page, request.PageSize, totalCount);
    }

    public async Task<(string FileName, string Csv)> ExportCsvAsync(
        Guid accountId, ListTransactionsRequest request, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(accountId, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        var items = await transactions.ListAsync(
            accountId, 0, TransactionStatementCsv.MaxExportRows, request.ToFilter(), cancellationToken);
        var dateStamp = timeProvider.GetUtcNow().ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

        return ($"novabank-{account.Iban.Value}-{dateStamp}.csv", TransactionStatementCsv.Format(account, items));
    }

    private async Task<IdempotentResult<TransactionDto>> MoveAsync(
        Guid accountId,
        string idempotencyKey,
        string requestHash,
        decimal? outgoingAmount,
        Func<Account, DateTimeOffset, AccountTransaction?> move,
        Func<Exception> rejected, // Hesap işlemi reddederse (null dönerse) fırlatılacak hata.
        CancellationToken cancellationToken)
    {
        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        // Aynı istek daha önce yapıldıysa tekrar yapılmaz; kayıtlı cevap döner.
        if (await idempotency.ClaimAsync<TransactionDto>(idempotencyKey, requestHash, cancellationToken) is { } replay)
        {
            return replay;
        }

        // Satır kilitlenir: aynı hesaptaki diğer işlemler bu iş bitene kadar bekler ve güncel bakiyeyi görür.
        var account = await accounts.FindForUpdateAsync(accountId, cancellationToken)
            ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        if (account.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        if (account.Status == AccountStatus.Frozen)
        {
            throw AccountErrors.Frozen();
        }

        var now = timeProvider.GetUtcNowInMicroseconds();
        if (outgoingAmount is { } outgoing)
        {
            var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
            var spentToday = await transactions.SumOutgoingSinceAsync(accountId, dayStart, cancellationToken);
            if (spentToday + outgoing > account.DailyOutgoingLimit)
            {
                throw AccountErrors.DailyLimitExceeded();
            }
        }

        var transaction = move(account, now)
            ?? throw rejected();

        // Bakiye, hareket ve idempotency cevabı birlikte yazılır.
        transactions.Add(transaction);
        var result = TransactionDto.From(transaction);
        await idempotency.CompleteAsync(idempotencyKey, result, cancellationToken);
        await work.CommitAsync(cancellationToken);

        return new IdempotentResult<TransactionDto>(result, Replayed: false);
    }
}
