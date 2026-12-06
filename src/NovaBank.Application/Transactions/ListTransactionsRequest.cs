using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

// Sayfalı hareket listesi ve isteğe bağlı tür/tarih filtreleri.
public sealed record ListTransactionsRequest(
    int Page = 1,
    int PageSize = 20,
    string? Type = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null)
{
    private static readonly IReadOnlyDictionary<string, AccountTransactionType> ValidTypes =
        new Dictionary<string, AccountTransactionType>(StringComparer.Ordinal)
        {
            [nameof(AccountTransactionType.Deposit)] = AccountTransactionType.Deposit,
            [nameof(AccountTransactionType.Withdrawal)] = AccountTransactionType.Withdrawal,
            [nameof(AccountTransactionType.TransferOut)] = AccountTransactionType.TransferOut,
            [nameof(AccountTransactionType.TransferIn)] = AccountTransactionType.TransferIn
        };

    public int GetSkip() => (Page - 1) * PageSize;

    public static bool IsValidType(string? value) =>
        string.IsNullOrEmpty(value) || ValidTypes.ContainsKey(value);

    public TransactionFilter ToFilter() =>
        new(string.IsNullOrEmpty(Type) ? null : ValidTypes[Type], From, To);
}
