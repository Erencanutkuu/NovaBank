using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Customers;
using NovaBank.Application.Exceptions;
using NovaBank.Application.Users;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Customers;

public sealed class UpdateCustomerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 19, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Validator_ReusesCustomerRules()
    {
        var validator = new UpdateCustomerRequestValidator();

        Assert.True(validator.Validate(new UpdateCustomerRequest("Eren", "Utku", "eren@example.com")).IsValid);
        var invalid = validator.Validate(new UpdateCustomerRequest("", new string('a', 101), "gecersiz"));
        Assert.Contains(invalid.Errors, x => x.PropertyName == "FirstName");
        Assert.Contains(invalid.Errors, x => x.PropertyName == "LastName");
        Assert.Contains(invalid.Errors, x => x.PropertyName == "Email");
    }

    [Fact]
    public async Task UpdateAsync_UpdatesCustomerAndLinkedUserEmailTogether()
    {
        var customer = Customer.Create("Eren", "Utku", "eski@example.com", Now);
        var user = User.CreateCustomer(customer.Id, "eski@example.com", "hash", Now);
        var service = CreateService(customer, user);

        var updated = await service.UpdateAsync(
            customer.Id,
            new UpdateCustomerRequest("Can", "Demir", "YENI@Example.com"),
            CancellationToken.None);

        Assert.Equal("Can", updated.FirstName);
        Assert.Equal("Demir", updated.LastName);
        Assert.Equal("yeni@example.com", updated.Email);
        Assert.Equal("yeni@example.com", user.Email);
    }

    [Fact]
    public async Task UpdateAsync_KeepingSameEmail_Succeeds()
    {
        var customer = Customer.Create("Eren", "Utku", "eren@example.com", Now);
        var service = CreateService(customer, linkedUser: null);

        var updated = await service.UpdateAsync(
            customer.Id,
            new UpdateCustomerRequest("Eren Can", "Utku", "EREN@EXAMPLE.COM"),
            CancellationToken.None);

        Assert.Equal("Eren Can", updated.FirstName);
        Assert.Equal("eren@example.com", updated.Email);
    }

    [Fact]
    public async Task UpdateAsync_ToExistingEmail_Throws7233()
    {
        var customer = Customer.Create("Eren", "Utku", "eren@example.com", Now);
        var service = CreateService(customer, linkedUser: null, takenEmail: "dolu@example.com");

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.UpdateAsync(
                customer.Id,
                new UpdateCustomerRequest("Eren", "Utku", "dolu@example.com"),
                CancellationToken.None));

        Assert.Equal(ErrorCodes.EmailAlreadyExists, error.ErrorCode);
        Assert.Equal("eren@example.com", customer.Email);
    }

    private static CustomerService CreateService(Customer customer, User? linkedUser, string? takenEmail = null) =>
        new(
            new FakeCustomerRepository(customer, takenEmail),
            new FakeUserRepository(linkedUser, takenEmail),
            new FakeUnitOfWork(),
            new AccessPolicy(new FakeStaffUser()),
            new FakeTimeProvider(Now));

    private sealed class FakeCustomerRepository(Customer customer, string? takenEmail) : ICustomerRepository
    {
        public Task AddAsync(Customer c, CancellationToken ct) => Task.CompletedTask;
        public Task<Customer?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(id == customer.Id ? customer : null);
        public Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult(id == customer.Id ? customer : null);
        public Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken ct) => Task.FromResult<IReadOnlyList<Customer>>([]);
        public Task<int> CountAsync(string? query, CancellationToken ct) => Task.FromResult(0);
        public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(id == customer.Id);
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct) => Task.FromResult(email == customer.Email || email == takenEmail);
    }

    private sealed class FakeUserRepository(User? user, string? takenEmail) : IUserRepository
    {
        public Task<User?> FindByEmailForUpdateAsync(string normalizedEmail, CancellationToken ct) => Task.FromResult<User?>(null);
        public Task<User?> FindForUpdateAsync(Guid id, CancellationToken ct) => Task.FromResult<User?>(null);
        public Task<User?> FindByCustomerForUpdateAsync(Guid customerId, CancellationToken ct) => Task.FromResult(user?.CustomerId == customerId ? user : null);
        public Task<User?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<User?>(null);
        public Task<Guid?> FindSecurityStampAsync(Guid id, CancellationToken ct) => Task.FromResult<Guid?>(null);
        public Task AddAsync(User u, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct) => Task.FromResult(normalizedEmail == user?.Email || normalizedEmail == takenEmail);
        public Task<bool> AnyStaffAsync(CancellationToken ct) => Task.FromResult(false);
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
