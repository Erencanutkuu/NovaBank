using NovaBank.Application.Common;
using NovaBank.Application.Customers;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Accounts;

public sealed class AccountService(
    IAccountRepository accounts,
    ICustomerRepository customers,
    IUnitOfWork unitOfWork,
    AccessPolicy access,
    TimeProvider timeProvider)
{
    public async Task<AccountDto> OpenAsync(
        Guid customerId, OpenAccountRequest request, CancellationToken cancellationToken)
    {
        await EnsureCustomerExistsAsync(customerId, cancellationToken);

        var account = Account.Open(
            customerId, Enum.Parse<Currency>(request.Currency), timeProvider.GetUtcNowInMicroseconds());

        await accounts.AddAsync(account, cancellationToken);

        return AccountDto.From(account);
    }

    public async Task<AccountDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountDto.From(await FindAsync(id, cancellationToken));

    public async Task<IReadOnlyList<AccountDto>> ListAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await EnsureCustomerExistsAsync(customerId, cancellationToken);

        var items = await accounts.ListByCustomerAsync(customerId, cancellationToken);

        return items.Select(AccountDto.From).ToList();
    }

    public async Task<CustomerSummaryDto> GetSummaryAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await EnsureCustomerExistsAsync(customerId, cancellationToken);

        var items = await accounts.ListByCustomerAsync(customerId, cancellationToken);
        var activeAccounts = items.Where(x => x.Status != AccountStatus.Closed).ToList();
        var closedCount = items.Count - activeAccounts.Count;

        var totals = activeAccounts
            .GroupBy(x => x.Currency)
            .OrderBy(g => g.Key)
            .Select(g => new CurrencyBalanceDto(g.Key.ToString(), g.Count(), g.Sum(x => x.Balance)))
            .ToList();

        return new CustomerSummaryDto(customerId, activeAccounts.Count, closedCount, totals);
    }

    public async Task<AccountDto> CloseAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        // Kilit sayesinde bakiye kontrolü ile kapatma arasına başka bir para hareketi giremez.
        var account = await accounts.FindForUpdateAsync(id, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        if (account.Balance != 0m)
        {
            throw AccountErrors.HasBalance();
        }

        if (!account.Close(timeProvider.GetUtcNowInMicroseconds()))
        {
            throw AccountErrors.Closed();
        }

        await work.CommitAsync(cancellationToken);

        return AccountDto.From(account);
    }

    public async Task<AccountDto> UpdateDailyLimitAsync(
        Guid id, UpdateDailyLimitRequest request, CancellationToken cancellationToken)
    {
        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        var account = await accounts.FindForUpdateAsync(id, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        if (account.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        if (account.Status == AccountStatus.Frozen)
        {
            throw AccountErrors.Frozen();
        }

        account.SetDailyOutgoingLimit(request.DailyOutgoingLimit);
        await work.CommitAsync(cancellationToken);

        return AccountDto.From(account);
    }

    public async Task<AccountDto> FreezeAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        var account = await accounts.FindForUpdateAsync(id, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        if (account.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        if (!account.Freeze())
        {
            throw AccountErrors.Frozen();
        }

        await work.CommitAsync(cancellationToken);

        return AccountDto.From(account);
    }

    public async Task<AccountDto> UnfreezeAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var work = await unitOfWork.BeginAsync(cancellationToken);

        var account = await accounts.FindForUpdateAsync(id, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);

        if (account.Status == AccountStatus.Closed)
        {
            throw AccountErrors.Closed();
        }

        account.Unfreeze();
        await work.CommitAsync(cancellationToken);

        return AccountDto.From(account);
    }

    private async Task<Account> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(id, cancellationToken) ?? throw AccountErrors.NotFound();
        access.EnsureCanAccessAccount(account);
        return account;
    }

    // Önce yetki: müşteri, başka bir müşterinin var olup olmadığını öğrenemez.
    private async Task EnsureCustomerExistsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        access.EnsureCanAccessCustomer(customerId);

        if (!await customers.ExistsAsync(customerId, cancellationToken))
        {
            throw CustomerErrors.NotFound();
        }
    }
}
