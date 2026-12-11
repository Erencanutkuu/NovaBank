using NovaBank.Application.Accounts;
using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Customers;
using NovaBank.Application.Exceptions;
using NovaBank.Domain.Accounts;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Accounts;

public sealed class AccountSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 19, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetSummaryAsync_AggregatesOpenAccountsByCurrencyAndCountsClosed()
    {
        var customerId = Guid.NewGuid();
        var try1 = Account.Open(customerId, Currency.TRY, Now);
        try1.Deposit(1_250.50m, Now);
        var try2 = Account.Open(customerId, Currency.TRY, Now);
        try2.Deposit(749.50m, Now);
        var usd = Account.Open(customerId, Currency.USD, Now);
        usd.Deposit(300m, Now);
        var closedEur = Account.Open(customerId, Currency.EUR, Now);
        closedEur.Close(Now);

        var service = CreateService(customerId, [usd, try1, closedEur, try2], isStaff: true);

        var summary = await service.GetSummaryAsync(customerId, CancellationToken.None);

        Assert.Equal(customerId, summary.CustomerId);
        Assert.Equal(3, summary.OpenAccountCount);
        Assert.Equal(1, summary.ClosedAccountCount);
        Assert.Collection(
            summary.TotalsByCurrency,
            t =>
            {
                Assert.Equal("TRY", t.Currency);
                Assert.Equal(2, t.AccountCount);
                Assert.Equal(2_000.00m, t.TotalBalance);
            },
            u =>
            {
                Assert.Equal("USD", u.Currency);
                Assert.Equal(1, u.AccountCount);
                Assert.Equal(300.00m, u.TotalBalance);
            });
    }

    [Fact]
    public async Task GetSummaryAsync_CustomerAccessingAnotherCustomer_Throws7232()
    {
        var ownerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var service = CreateService(otherId, [], isStaff: false, currentCustomerId: ownerId);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.GetSummaryAsync(otherId, CancellationToken.None));

        Assert.Equal(ErrorCodes.CustomerNotFound, error.ErrorCode);
    }

    private static AccountService CreateService(
        Guid existingCustomerId,
        IReadOnlyList<Account> list,
        bool isStaff,
        Guid? currentCustomerId = null) =>
        new(
            new FakeAccountRepository(list),
            new FakeCustomerRepository(existingCustomerId),
            new FakeUnitOfWork(),
            new AccessPolicy(new FakeCurrentUser(isStaff, currentCustomerId)),
            new FakeTimeProvider(Now));

    private sealed class FakeAccountRepository(IReadOnlyList<Account> list) : IAccountRepository
    {
        public Task AddAsync(Account account, CancellationToken ct) => Task.CompletedTask;
        public Task<Account?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<Account?>(null);
        public Task<Account?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult<Account?>(null);
        public Task<Account?> FindByIbanAsync(Iban iban, CancellationToken ct) => Task.FromResult<Account?>(null);
        public Task<IReadOnlyList<Account>> ListByCustomerAsync(Guid customerId, CancellationToken ct) => Task.FromResult(list);
    }

    private sealed class FakeCustomerRepository(Guid existingCustomerId) : ICustomerRepository
    {
        public Task AddAsync(Customer customer, CancellationToken ct) => Task.CompletedTask;
        public Task<Customer?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult<Customer?>(null);
        public Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken ct) => Task.FromResult<IReadOnlyList<Customer>>([]);
        public Task<int> CountAsync(string? query, CancellationToken ct) => Task.FromResult(0);
        public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(id == existingCustomerId);
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct) => Task.FromResult(false);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class FakeCurrentUser(bool isStaff, Guid? customerId) : ICurrentUser
    {
        public Guid UserId => Guid.NewGuid();
        public UserRole Role => isStaff ? UserRole.Staff : UserRole.Customer;
        public Guid? CustomerId => customerId;
        public bool IsStaff => isStaff;
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
