using System.Globalization;
using System.Text;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

// Hesap hareketlerini Excel uyumlu (UTF-8 BOM) ve formül enjeksiyonuna karşı güvenli CSV biçimine çevirir.
public static class TransactionStatementCsv
{
    public const int MaxExportRows = 10_000;

    public static string Format(Account account, IReadOnlyList<AccountTransaction> items)
    {
        var sb = new StringBuilder();
        sb.Append('\uFEFF');
        sb.Append("Tarih,İşlem,Tutar,Para Birimi,Kalan Bakiye,Karşı IBAN,Açıklama\r\n");

        var currency = account.Currency.ToString();

        foreach (var item in items)
        {
            var incoming = item.Type is AccountTransactionType.Deposit or AccountTransactionType.TransferIn;
            var signedAmount = (incoming ? item.Amount : -item.Amount).ToString("0.00", CultureInfo.InvariantCulture);

            sb.Append(item.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(TypeLabel(item.Type));
            sb.Append(',');
            sb.Append(signedAmount);
            sb.Append(',');
            sb.Append(currency);
            sb.Append(',');
            sb.Append(item.BalanceAfter.ToString("0.00", CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(item.CounterpartyIban?.Value ?? "");
            sb.Append(',');
            sb.Append(EscapeCell(item.Description));
            sb.Append("\r\n");
        }

        return sb.ToString();
    }

    private static string TypeLabel(AccountTransactionType type) => type switch
    {
        AccountTransactionType.Deposit => "Para yatırma",
        AccountTransactionType.Withdrawal => "Para çekme",
        AccountTransactionType.TransferOut => "Giden havale",
        AccountTransactionType.TransferIn => "Gelen havale",
        _ => type.ToString()
    };

    // RFC 4180 kaçışı + Excel/Calc formül enjeksiyonu (=, +, -, @, tab, CR) koruması.
    private static string EscapeCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        var safe = value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? "'" + value
            : value;

        return safe.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{safe.Replace("\"", "\"\"")}\""
            : safe;
    }
}
