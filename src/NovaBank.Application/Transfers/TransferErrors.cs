using NovaBank.Application.Constants;
using NovaBank.Application.Exceptions;

namespace NovaBank.Application.Transfers;

public static class TransferErrors
{
    public static BusinessException RecipientNotFound() =>
        new(ErrorCodes.RecipientNotFound, "Alıcı hesap bulunamadı.");

    public static BusinessException SameAccount() =>
        new(ErrorCodes.SameAccountTransfer, "Aynı hesaba havale yapılamaz.");

    public static BusinessException CurrencyMismatch() =>
        new(ErrorCodes.CurrencyMismatch, "Hesapların para birimi farklı.");

    public static BusinessException RecipientClosed() =>
        new(ErrorCodes.AccountClosed, "Alıcı hesap kapalı.");

    public static BusinessException RecipientFrozen() =>
        new(ErrorCodes.AccountFrozen, "Alıcı hesap dondurulmuş.");

    public static BusinessException RecipientMaxBalanceExceeded() =>
        new(ErrorCodes.MaxBalanceExceeded, "Alıcı hesap bakiyesi üst sınırı aşılır.");
}
