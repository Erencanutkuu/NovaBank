using NovaBank.Domain.Users;

namespace NovaBank.Domain.Tests;

public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CreateCustomer_SetsFields()
    {
        var customerId = Guid.NewGuid();

        var user = User.CreateCustomer(customerId, " Eren@Example.COM ", "hash", Now);

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("eren@example.com", user.Email);
        Assert.Equal("hash", user.PasswordHash);
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.Equal(customerId, user.CustomerId);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockedUntil);
        Assert.Equal(Now, user.CreatedAt);
    }

    [Fact]
    public void CreateStaff_HasNoCustomer()
    {
        var user = User.CreateStaff("Admin@NovaBank.local", "hash", Now);

        Assert.Equal(UserRole.Staff, user.Role);
        Assert.Null(user.CustomerId);
        Assert.Equal("admin@novabank.local", user.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithEmptyHash_Throws(string hash)
    {
        Assert.Throws<ArgumentException>(() => User.CreateStaff("a@b.c", hash, Now));
        Assert.Throws<ArgumentException>(() => User.CreateCustomer(Guid.NewGuid(), "a@b.c", hash, Now));
    }

    [Fact]
    public void CreateCustomer_WithEmptyCustomerId_Throws()
    {
        Assert.Throws<ArgumentException>(() => User.CreateCustomer(Guid.Empty, "a@b.c", "hash", Now));
    }

    [Fact]
    public void FourFailures_DoNotLock()
    {
        var user = User.CreateStaff("a@b.c", "hash", Now);

        for (var i = 0; i < 4; i++)
        {
            user.RecordFailedLogin(Now);
        }

        Assert.False(user.IsLockedOut(Now));
        Assert.Equal(4, user.FailedLoginCount);
    }

    [Fact]
    public void FifthFailure_LocksFor15Minutes()
    {
        var user = User.CreateStaff("a@b.c", "hash", Now);

        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RecordFailedLogin(Now);
        }

        Assert.Equal(Now + User.LockoutDuration, user.LockedUntil);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.True(user.IsLockedOut(Now));
        Assert.True(user.IsLockedOut(Now + TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1)));
        Assert.False(user.IsLockedOut(Now + TimeSpan.FromMinutes(15)));
    }

    [Fact]
    public void FailureAfterLockExpires_StartsNewCount()
    {
        var user = User.CreateStaff("a@b.c", "hash", Now);
        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RecordFailedLogin(Now);
        }

        var later = Now + User.LockoutDuration;
        user.RecordFailedLogin(later);

        Assert.False(user.IsLockedOut(later));
        Assert.Null(user.LockedUntil);
        Assert.Equal(1, user.FailedLoginCount);
    }

    [Fact]
    public void SuccessfulLogin_ResetsCounter()
    {
        var user = User.CreateStaff("a@b.c", "hash", Now);
        user.RecordFailedLogin(Now);
        user.RecordFailedLogin(Now);

        user.RecordSuccessfulLogin();

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockedUntil);
    }

    [Fact]
    public void Create_GeneratesNonEmptySecurityStamp()
    {
        var first = User.CreateStaff("a@b.c", "hash", Now);
        var second = User.CreateCustomer(Guid.NewGuid(), "c@d.e", "hash", Now);

        Assert.NotEqual(Guid.Empty, first.SecurityStamp);
        Assert.NotEqual(Guid.Empty, second.SecurityStamp);
        Assert.NotEqual(first.SecurityStamp, second.SecurityStamp);
    }

    [Fact]
    public void ChangePassword_UpdatesHashRotatesStampAndClearsLockout()
    {
        var user = User.CreateStaff("a@b.c", "old-hash", Now);
        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RecordFailedLogin(Now);
        }

        var originalStamp = user.SecurityStamp;

        user.ChangePassword("new-hash");

        Assert.Equal("new-hash", user.PasswordHash);
        Assert.NotEqual(originalStamp, user.SecurityStamp);
        Assert.NotEqual(Guid.Empty, user.SecurityStamp);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockedUntil);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ChangePassword_WithEmptyHash_Throws(string hash)
    {
        var user = User.CreateStaff("a@b.c", "old-hash", Now);

        Assert.Throws<ArgumentException>(() => user.ChangePassword(hash));
    }

    [Fact]
    public void RotateSecurityStamp_AssignsNewNonEmptyStamp()
    {
        var user = User.CreateStaff("a@b.c", "hash", Now);
        var originalStamp = user.SecurityStamp;

        user.RotateSecurityStamp();

        Assert.NotEqual(originalStamp, user.SecurityStamp);
        Assert.NotEqual(Guid.Empty, user.SecurityStamp);
    }

    [Fact]
    public void ChangeEmail_NormalizesEmail()
    {
        var user = User.CreateCustomer(Guid.NewGuid(), "old@example.com", "hash", Now);

        user.ChangeEmail("  NEW@Example.COM  ");

        Assert.Equal("new@example.com", user.Email);
    }
}
