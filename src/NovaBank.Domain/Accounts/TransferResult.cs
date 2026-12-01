namespace NovaBank.Domain.Accounts;

public enum TransferStatus
{
    Succeeded,
    InsufficientBalance, // Gönderenin bakiyesi yetmiyor.
    MaxBalanceExceeded // Alıcının bakiyesi üst sınırı aşar.
}

// Başarılıysa iki hareket de doludur; reddedildiyse ikisi de null'dır ve hiçbir bakiye değişmemiştir.
public sealed record TransferResult(
    TransferStatus Status, AccountTransaction? Outgoing, AccountTransaction? Incoming)
{
    internal static TransferResult Rejected(TransferStatus status) => new(status, null, null);
}
