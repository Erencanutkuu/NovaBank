using NovaBank.Application.Accounts;
using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Customers;
using NovaBank.Application.Exceptions;
using NovaBank.Application.Transactions;
using NovaBank.Application.Transfers;
using NovaBank.Domain.Accounts;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Accounts;

public sealed class DailyOutgoingLimitTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Validator_ValidatesBoundaries()
    {
        var validator = new UpdateDailyLimitRequestValidator();

        Assert.True(validator.Validate(new UpdateDailyLimitRequest(1m)).IsValid);
        Assert.True(validator.Validate(new UpdateDailyLimitRequest(1_000_000m)).IsValid);
        Assert.False(validator.Validate(new UpdateDailyLimitRequest(0m)).IsValid);
        Assert.False(validator.Validate(new UpdateDailyLimitRequest(10.001m)).IsValid);
        Assert.False(validator.Validate(new UpdateDailyLimitRequest(1_000_000.01m)).IsValid);
    }

    [Fact]
    public async Task UpdateDailyLimitAsync_UpdatesOpenAccount()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        var service = new AccountService(
            new FakeAccountRepository(account),
            new FakeCustomerRepository(),
            new FakeUnitOfWork(),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

        var updated = await service.UpdateDailyLimitAsync(
            account.Id, new UpdateDailyLimitRequest(15_000m), CancellationToken.None);

        Assert.Equal(15_000m, updated.DailyOutgoingLimit);
        Assert.Equal(15_000m, account.DailyOutgoingLimit);
    }

    [Fact]
    public async Task WithdrawAsync_ExceedingDailyLimit_Throws7564()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        account.Deposit(10_000m, Now);
        account.SetDailyOutgoingLimit(1_000m);

        var txRepo = new FakeTransactionRepository { OutgoingToday = 700m };
        var service = new TransactionService(
            new FakeAccountRepository(account),
            txRepo,
            new FakeUnitOfWork(),
            new IdempotencyGuard(new FakeIdempotencyStore(), new FakeStaffUser(), new FakeTimeProvider(Now)),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.WithdrawAsync(account.Id, "key-1", new MoveMoneyRequest(300.01m), CancellationToken.None));

        Assert.Equal(ErrorCodes.DailyLimitExceeded, error.ErrorCode);
        Assert.Equal(10_000m, account.Balance);
        Assert.Empty(txRepo.Added);
    }

    [Fact]
    public async Task TransferAsync_ExceedingDailyLimit_Throws7564()
    {
        var from = Account.Open(Guid.NewGuid(), Currency.TRY, Now);
        from.Deposit(10_000m, Now);
        from.SetDailyOutgoingLimit(1_000m);
        var to = Account.Open(Guid.NewGuid(), Currency.TRY, Now);

        var txRepo = new FakeTransactionRepository { OutgoingToday = 600m };
        var service = new TransferService(
            new FakeAccountRepository(from, to),
            txRepo,
            new FakeUnitOfWork(),
            new IdempotencyGuard(new FakeIdempotencyStore(), new FakeStaffUser(), new FakeTimeProvider(Now)),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.TransferAsync(from.Id, "key-2", new TransferRequest(to.Iban.Value, 400.01m, null), CancellationToken.None));

        Assert.Equal(ErrorCodes.DailyLimitExceeded, error.ErrorCode);
        Assert.Equal(10_000m, from.Balance);
        Assert.Equal(0m, to.Balance);
        Assert.Empty(txRepo.Added);
    }

    private sealed class FakeAccountRepository(params Account[] accounts) : IAccountRepository
    {
        public Task AddAsync(Account account, CancellationToken ct) => Task.CompletedTask;
        public Task<Account?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(accounts.FirstOrDefault(a => a.Id == id));
        public Task<Account?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult(accounts.FirstOrDefault(a => a.Id == id));
        public Task<Account?> FindByIbanAsync(Iban iban, CancellationToken ct) => Task.FromResult(accounts.FirstOrDefault(a => a.Iban == iban));
        public Task<IReadOnlyList<Account>> ListByCustomerAsync(Guid customerId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Account>>(accounts);
    }

    private sealed class FakeCustomerRepository : ICustomerRepository
    {
        public Task AddAsync(Customer customer, CancellationToken ct) => Task.CompletedTask;
        public Task<Customer?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken ct) => Task.FromResult<IReadOnlyList<Customer>>([]);
        public Task<int> CountAsync(string? query, CancellationToken ct) => Task.FromResult(0);
        public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct) => Task.FromResult(false);
    }

    private sealed class FakeTransactionRepository : ITransactionRepository
    {
        public decimal OutgoingToday { get; set; }
        public List<AccountTransaction> Added { get; } = [];
        public void Add(AccountTransaction transaction) => Added.Add(transaction);
        public Task<IReadOnlyList<AccountTransaction>> ListAsync(Guid accountId, int skip, int take, TransactionFilter filter, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountTransaction>>([]);
        public Task<int> CountAsync(Guid accountId, TransactionFilter filter, CancellationToken ct) => Task.FromResult(0);
        public Task<decimal> SumOutgoingSinceAsync(Guid accountId, DateTimeOffset sinceUtc, CancellationToken ct) => Task.FromResult(OutgoingToday);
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
