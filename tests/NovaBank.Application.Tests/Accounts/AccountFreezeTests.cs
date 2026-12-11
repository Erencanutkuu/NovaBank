using NovaBank.Application.Accounts;
using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Customers;
using NovaBank.Application.Exceptions;
using NovaBank.Application.Transactions;
using NovaBank.Domain.Accounts;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Accounts;

public sealed class AccountFreezeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task FreezeAndUnfreeze_UpdatesAccountStatus()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        var service = CreateAccountService(account);

        var frozen = await service.FreezeAsync(account.Id, CancellationToken.None);
        Assert.Equal("Frozen", frozen.Status);

        var secondFreeze = await Assert.ThrowsAsync<BusinessException>(() =>
            service.FreezeAsync(account.Id, CancellationToken.None));
        Assert.Equal(ErrorCodes.AccountFrozen, secondFreeze.ErrorCode);

        var unfrozen = await service.UnfreezeAsync(account.Id, CancellationToken.None);
        Assert.Equal("Open", unfrozen.Status);
    }

    [Fact]
    public async Task WithdrawFromFrozenAccount_Throws7565()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        account.Deposit(1_000m, Now);
        account.Freeze();

        var service = new TransactionService(
            new FakeAccountRepository(account),
            new FakeTransactionRepository(),
            new FakeUnitOfWork(),
            new IdempotencyGuard(new FakeIdempotencyStore(), new FakeStaffUser(), new FakeTimeProvider(Now)),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.WithdrawAsync(account.Id, "freeze-key", new MoveMoneyRequest(50m), CancellationToken.None));

        Assert.Equal(ErrorCodes.AccountFrozen, error.ErrorCode);
        Assert.Equal(1_000m, account.Balance);
    }

    private static AccountService CreateAccountService(Account account) =>
        new(
            new FakeAccountRepository(account),
            new FakeCustomerRepository(),
            new FakeUnitOfWork(),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

    private sealed class FakeAccountRepository(Account account) : IAccountRepository
    {
        public Task AddAsync(Account a, CancellationToken ct) => Task.CompletedTask;
        public Task<Account?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(id == account.Id ? account : null);
        public Task<Account?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult(id == account.Id ? account : null);
        public Task<Account?> FindByIbanAsync(Iban iban, CancellationToken ct) => Task.FromResult(iban == account.Iban ? account : null);
        public Task<IReadOnlyList<Account>> ListByCustomerAsync(Guid customerId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Account>>([account]);
    }

    private sealed class FakeCustomerRepository : ICustomerRepository
    {
        public Task AddAsync(Customer c, CancellationToken ct) => Task.CompletedTask;
        public Task<Customer?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken ct) => Task.FromResult<IReadOnlyList<Customer>>([]);
        public Task<int> CountAsync(string? query, CancellationToken ct) => Task.FromResult(0);
        public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct) => Task.FromResult(false);
    }

    private sealed class FakeTransactionRepository : ITransactionRepository
    {
        public void Add(AccountTransaction transaction) { }
        public Task<IReadOnlyList<AccountTransaction>> ListAsync(Guid accountId, int skip, int take, TransactionFilter filter, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountTransaction>>([]);
        public Task<int> CountAsync(Guid accountId, TransactionFilter filter, CancellationToken ct) => Task.FromResult(0);
        public Task<decimal> SumOutgoingSinceAsync(Guid accountId, DateTimeOffset sinceUtc, CancellationToken ct) => Task.FromResult(0m);
    }

    private sealed class FakeIdempotencyStore : IIdempotencyStore
    {
        public Task<bool> TryClaimAsync(string key, string requestHash, DateTimeOffset now, CancellationToken ct) => Task.FromResult(true);
        public Task<IdempotencyEntry> GetAsync(string key, CancellationToken ct) => throw new NotImplementedException();
        public Task CompleteAsync(string key, string responseJson, CancellationToken ct) => Task.CompletedTask;
        public Task<int> DeleteExpiredAsync(DateTimeOffset olderThan, CancellationToken ct) => Task.FromResult(0);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct) => Task.FromResult<IUnitOfWorkTransaction>(new FakeTx());
        private sealed class FakeTx : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken ct) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FakeStaffUser : ICurrentUser
    {
        public Guid UserId => Guid.NewGuid();
        public UserRole Role => UserRole.Staff;
        public Guid? CustomerId => null;
        public bool IsStaff => true;
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
