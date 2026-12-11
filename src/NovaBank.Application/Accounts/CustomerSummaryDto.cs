namespace NovaBank.Application.Accounts;

public sealed record CurrencyBalanceDto(string Currency, int AccountCount, decimal TotalBalance);

public sealed record CustomerSummaryDto(
    Guid CustomerId,
    int OpenAccountCount,
    int ClosedAccountCount,
    IReadOnlyList<CurrencyBalanceDto> TotalsByCurrency);
