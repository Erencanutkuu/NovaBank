namespace NovaBank.Application.Auth;

// Başarısız giriş ve kilit olaylarını e-posta/şifre sızdırmadan yalnızca kullanıcı kimliğiyle kaydeder.
public interface IAuthAuditLogger
{
    void LoginFailed(Guid userId, int failedLoginCount, bool lockedOut);
    void LoginRejectedLockedOut(Guid userId);
}
