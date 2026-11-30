namespace NovaBank.Application.Transfers;

// Havale isteği. Gönderen hesap adresten (route) gelir.
public sealed record TransferRequest(string? ToIban, decimal Amount, string? Description)
{
    // Kullanıcı IBAN'ı boşluklu veya küçük harfle yazabilir: "tr12 3456 ..." -> "TR123456...".
    public static string NormalizeIban(string? iban) =>
        string.Concat((iban ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
}
