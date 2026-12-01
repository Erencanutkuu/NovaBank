using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Exceptions;
using NovaBank.Domain.Accounts;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Common;

public sealed class AccessPolicyTests
{
    private sealed record FakeUser(UserRole Role, Guid? CustomerId) : ICurrentUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public bool IsStaff => Role == UserRole.Staff;
    }

    private static readonly Guid Mine = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static AccessPolicy Customer() => new(new FakeUser(UserRole.Customer, Mine));
    private static AccessPolicy Staff() => new(new FakeUser(UserRole.Staff, null));

    [Fact]
    public void Staff_CanAccessAnything()
    {
        Staff().EnsureCanAccessCustomer(Guid.NewGuid());
        Staff().EnsureCanAccessAccount(Account.Open(Guid.NewGuid(), Currency.TRY, Now));
    }

    [Fact]
    public void Customer_CanAccessOwn()
    {
        Customer().EnsureCanAccessCustomer(Mine);
        Customer().EnsureCanAccessAccount(Account.Open(Mine, Currency.TRY, Now));
    }

    [Fact]
    public void Customer_OtherCustomer_LooksNotFound()
    {
        var error = Assert.Throws<BusinessException>(() => Customer().EnsureCanAccessCustomer(Guid.NewGuid()));

        Assert.Equal(ErrorCodes.CustomerNotFound, error.ErrorCode);
    }

    [Fact]
    public void Customer_OtherAccount_LooksNotFound()
    {
        var error = Assert.Throws<BusinessException>(
            () => Customer().EnsureCanAccessAccount(Account.Open(Guid.NewGuid(), Currency.TRY, Now)));

        Assert.Equal(ErrorCodes.AccountNotFound, error.ErrorCode);
    }
}
