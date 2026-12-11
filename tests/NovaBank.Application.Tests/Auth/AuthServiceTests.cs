using FluentValidation;
using NovaBank.Application.Auth;
using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Application.Customers;
using NovaBank.Application.Exceptions;
using NovaBank.Application.Users;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Tests.Auth;

public sealed class AuthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EnsureBootstrapStaff_RejectsKnownDevPasswordOutsideDevelopment()
    {
        var users = new FakeUserRepository();
        var service = CreateService(users);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.EnsureBootstrapStaffAsync(
                "admin@novabank.local",
                AuthService.DevBootstrapPassword,
                allowDevPassword: false,
                CancellationToken.None));

        Assert.Contains("Development", error.Message);
        Assert.Empty(users.Added);
    }

    [Fact]
    public async Task EnsureBootstrapStaff_AllowsKnownDevPasswordInDevelopment()
    {
        var users = new FakeUserRepository();
        var service = CreateService(users);

        await service.EnsureBootstrapStaffAsync(
            "admin@novabank.local",
            AuthService.DevBootstrapPassword,
            allowDevPassword: true,
            CancellationToken.None);

        Assert.Single(users.Added);
    }

    [Fact]
    public async Task Login_WrongPassword_RecordsSecurityAuditWithUserId()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:dogru-sifre-123", Now);
        var users = new FakeUserRepository { Existing = user };
        var audit = new FakeAuthAuditLogger();
        var service = CreateService(users, audit);

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.LoginAsync(new LoginRequest("staff@novabank.local", "yanlis-sifre"), CancellationToken.None));

        var entry = Assert.Single(audit.FailedLogins);
        Assert.Equal((user.Id, 1, false), entry);
        Assert.Empty(audit.LockedOutRejections);
    }

    [Fact]
    public async Task Login_LockedOutUser_RecordsLockedOutAuditWithUserId()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:dogru-sifre-123", Now);
        for (var i = 0; i < User.MaxFailedLogins; i++)
        {
            user.RecordFailedLogin(Now);
        }

        var users = new FakeUserRepository { Existing = user };
        var audit = new FakeAuthAuditLogger();
        var service = CreateService(users, audit);

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.LoginAsync(new LoginRequest("staff@novabank.local", "dogru-sifre-123"), CancellationToken.None));

        Assert.Equal([user.Id], audit.LockedOutRejections);
        Assert.Empty(audit.FailedLogins);
    }

    [Fact]
    public async Task ChangePassword_UpdatesPasswordRotatesStampAndReturnsSession()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:eski-sifre-123", Now);
        var originalStamp = user.SecurityStamp;
        var users = new FakeUserRepository { Existing = user };
        var service = CreateService(users, currentUserId: user.Id);

        var session = await service.ChangePasswordAsync(
            new ChangePasswordRequest("eski-sifre-123", "yeni-sifre-456"), CancellationToken.None);

        Assert.Equal("hash:yeni-sifre-456", user.PasswordHash);
        Assert.NotEqual(originalStamp, user.SecurityStamp);
        Assert.Equal(user.SecurityStamp, session.SecurityStamp);
        Assert.Equal(user.Id, session.Me.Id);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ThrowsInvalidCurrentPassword()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:eski-sifre-123", Now);
        var originalStamp = user.SecurityStamp;
        var users = new FakeUserRepository { Existing = user };
        var service = CreateService(users, currentUserId: user.Id);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.ChangePasswordAsync(new ChangePasswordRequest("yanlis-sifre", "yeni-sifre-456"), CancellationToken.None));

        Assert.Equal(ErrorCodes.InvalidCurrentPassword, error.ErrorCode);
        Assert.Equal("hash:eski-sifre-123", user.PasswordHash);
        Assert.Equal(originalStamp, user.SecurityStamp);
    }

    [Fact]
    public async Task ChangePassword_SameAsEmail_ThrowsValidationException()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:eski-sifre-123", Now);
        var users = new FakeUserRepository { Existing = user };
        var service = CreateService(users, currentUserId: user.Id);

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            service.ChangePasswordAsync(new ChangePasswordRequest("eski-sifre-123", "STAFF@novabank.local"), CancellationToken.None));

        Assert.Contains(error.Errors, x => x.PropertyName == "NewPassword");
    }

    [Fact]
    public async Task RevokeSession_InvalidatesOldStamp()
    {
        var user = User.CreateStaff("staff@novabank.local", "hash:eski-sifre-123", Now);
        var oldStamp = user.SecurityStamp;
        var users = new FakeUserRepository { Existing = user };
        var service = CreateService(users, currentUserId: user.Id);

        Assert.True(await service.IsSecurityStampValidAsync(user.Id, oldStamp, CancellationToken.None));

        await service.RevokeSessionAsync(user.Id, CancellationToken.None);

        Assert.False(await service.IsSecurityStampValidAsync(user.Id, oldStamp, CancellationToken.None));
        Assert.True(await service.IsSecurityStampValidAsync(user.Id, user.SecurityStamp, CancellationToken.None));
    }

    private static AuthService CreateService(
        FakeUserRepository users,
        FakeAuthAuditLogger? audit = null,
        Guid? currentUserId = null) =>
        new(
            users,
            new FakeCustomerRepository(),
            new FakePasswordHasher(),
            new FakeUnitOfWork(),
            new FakeTimeProvider(Now),
            new FakeCurrentUser(currentUserId ?? Guid.Empty),
            audit ?? new FakeAuthAuditLogger());

    private sealed class FakeAuthAuditLogger : IAuthAuditLogger
    {
        public List<(Guid UserId, int FailedCount, bool LockedOut)> FailedLogins { get; } = [];
        public List<Guid> LockedOutRejections { get; } = [];

        public void LoginFailed(Guid userId, int failedLoginCount, bool lockedOut) =>
            FailedLogins.Add((userId, failedLoginCount, lockedOut));

        public void LoginRejectedLockedOut(Guid userId) =>
            LockedOutRejections.Add(userId);
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Added { get; } = [];
        public User? Existing { get; set; }

        public Task<User?> FindByEmailForUpdateAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.Email == normalizedEmail ? Existing : null);

        public Task<User?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.Id == id ? Existing : null);

        public Task<User?> FindByCustomerForUpdateAsync(Guid customerId, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.CustomerId == customerId ? Existing : null);

        public Task<User?> FindAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.Id == id ? Existing : null);

        public Task<Guid?> FindSecurityStampAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.Id == id ? (Guid?)Existing.SecurityStamp : null);

        public Task AddAsync(User user, CancellationToken cancellationToken)
        {
            Added.Add(user);
            return Task.CompletedTask;
        }

        public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(Existing?.Email == normalizedEmail);

        public Task<bool> AnyStaffAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Added.Any(u => u.Role == UserRole.Staff));
    }

    private sealed class FakeCustomerRepository : ICustomerRepository
    {
        public Task AddAsync(Customer customer, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<Customer?> FindAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<Customer?>(null);
        public Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<Customer?>(null);
        public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Customer>>([]);
        public Task<int> CountAsync(string? query, CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"hash:{password}";
        public bool Verify(string passwordHash, string password) => passwordHash == $"hash:{password}";
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IUnitOfWorkTransaction>(new FakeTx());

        private sealed class FakeTx : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid UserId => userId;
        public UserRole Role => UserRole.Staff;
        public Guid? CustomerId => null;
        public bool IsStaff => true;
    }
}
