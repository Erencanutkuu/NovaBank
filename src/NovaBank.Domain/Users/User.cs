using NovaBank.Domain.Customers;

namespace NovaBank.Domain.Users;

// Giriş yapabilen kişi. Müşteri kaydından (Customer) ayrıdır: personelin müşteri kaydı yoktur,
// personelin açtığı müşterinin de (henüz) kullanıcısı yoktur.
public sealed class User
{
    public const int MaxFailedLogins = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public Guid? CustomerId { get; private set; } // Yalnız müşteri kullanıcısında dolu.
    public Guid SecurityStamp { get; private set; } // Çıkışta ve şifre değişiminde yenilenir; eski cookie'leri geçersiz kılar.
    public int FailedLoginCount { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private User() { } // EF Core ve Create metotları kullanır.

    public static User CreateCustomer(Guid customerId, string email, string passwordHash, DateTimeOffset now)
    {
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException("Müşteri kullanıcısının müşteri kaydı olmalıdır.", nameof(customerId));
        }

        return Create(UserRole.Customer, customerId, email, passwordHash, now);
    }

    public static User CreateStaff(string email, string passwordHash, DateTimeOffset now) =>
        Create(UserRole.Staff, null, email, passwordHash, now);

    private static User Create(UserRole role, Guid? customerId, string email, string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        return new User
        {
            Id = Guid.NewGuid(),
            Email = Customer.NormalizeEmail(email),
            PasswordHash = passwordHash,
            Role = role,
            CustomerId = customerId,
            SecurityStamp = Guid.NewGuid(),
            CreatedAt = now
        };
    }

    public bool IsLockedOut(DateTimeOffset now) => LockedUntil > now;

    // Art arda MaxFailedLogins hatalı denemede hesap LockoutDuration boyunca kilitlenir.
    public void RecordFailedLogin(DateTimeOffset now)
    {
        // Süresi dolmuş kilit temizlenir; sayım yeniden başlar.
        if (LockedUntil is not null && LockedUntil <= now)
        {
            LockedUntil = null;
            FailedLoginCount = 0;
        }

        FailedLoginCount++;

        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockedUntil = now + LockoutDuration;
            FailedLoginCount = 0;
        }
    }

    public void RecordSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LockedUntil = null;
    }

    // Şifre değiştiğinde tüm eski oturumlar düşer ve varsa kilit sayacı temizlenir.
    public void ChangePassword(string newPasswordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPasswordHash);

        PasswordHash = newPasswordHash;
        FailedLoginCount = 0;
        LockedUntil = null;
        RotateSecurityStamp();
    }

    public void RotateSecurityStamp() => SecurityStamp = Guid.NewGuid();

    public void ChangeEmail(string email) => Email = Customer.NormalizeEmail(email);
}
