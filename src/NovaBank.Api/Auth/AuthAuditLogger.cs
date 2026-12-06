using NovaBank.Application.Auth;

namespace NovaBank.Api.Auth;

// E-posta veya şifre yazmadan yalnızca UserId ile başarısız giriş iz kaydı tutar.
public sealed class AuthAuditLogger(ILogger<AuthAuditLogger> logger) : IAuthAuditLogger
{
    public void LoginFailed(Guid userId, int failedLoginCount, bool lockedOut) =>
        logger.LogWarning(
            "Başarısız giriş denemesi {UserId} (HataSayisi={FailedLoginCount}, Kilitli={LockedOut})",
            userId, failedLoginCount, lockedOut);

    public void LoginRejectedLockedOut(Guid userId) =>
        logger.LogWarning("Kilitli hesaba giriş denemesi reddedildi {UserId}", userId);
}
