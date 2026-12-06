using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transactions;

public sealed record TransactionFilter(
    AccountTransactionType? Type = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);
