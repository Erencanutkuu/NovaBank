using Microsoft.AspNetCore.Identity;

namespace NovaBank.Infrastructure.Security;

// ASP.NET Core Identity'nin hash'leyicisi: PBKDF2 (HMAC-SHA512, 100.000 tur, rastgele salt).
// Hash metni sürüm bilgisini taşır; ileride ayar güçlenirse eski hash'ler yine doğrulanır.
public sealed class PasswordHasher : NovaBank.Application.Users.IPasswordHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Subject = new(); // Hasher kullanıcı nesnesine bakmaz.

    public string Hash(string password) => Hasher.HashPassword(Subject, password);

    public bool Verify(string passwordHash, string password) =>
        Hasher.VerifyHashedPassword(Subject, passwordHash, password) != PasswordVerificationResult.Failed;
}
