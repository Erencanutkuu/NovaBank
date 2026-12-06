using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace NovaBank.Infrastructure.Security;

// ASP.NET Core Identity'nin hash'leyicisi: PBKDF2 (HMAC-SHA512, 210.000 tur, rastgele salt).
// Hash metni sürüm ve tur bilgisini taşır; eski hash'ler yine doğrulanır.
public sealed class PasswordHasher : NovaBank.Application.Users.IPasswordHasher
{
    public const int IterationCount = 210_000;

    private static readonly PasswordHasher<object> Hasher = new(
        Options.Create(new PasswordHasherOptions { IterationCount = IterationCount }));

    private static readonly object Subject = new(); // Hasher kullanıcı nesnesine bakmaz.

    public string Hash(string password) => Hasher.HashPassword(Subject, password);

    public bool Verify(string passwordHash, string password) =>
        Hasher.VerifyHashedPassword(Subject, passwordHash, password) != PasswordVerificationResult.Failed;
}
