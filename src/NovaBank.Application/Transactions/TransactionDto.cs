using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

// TransferId, CounterpartyIban ve Description yalnızca havalede doludur.
public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    string Type,
    decimal Amount,
    decimal BalanceAfter,
    DateTimeOffset CreatedAt,
    Guid? TransferId,
    string? CounterpartyIban,
    string? Description)
{
    public static TransactionDto From(AccountTransaction transaction) => new(
        transaction.Id,
        transaction.AccountId,
        transaction.Type.ToString(),
        transaction.Amount,
        transaction.BalanceAfter,
        transaction.CreatedAt,
        transaction.TransferId,
        transaction.CounterpartyIban?.Value,
        transaction.Description);
}
