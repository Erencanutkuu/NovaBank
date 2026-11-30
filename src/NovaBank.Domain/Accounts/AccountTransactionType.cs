namespace NovaBank.Domain.Accounts;

public enum AccountTransactionType
{
    Deposit,
    Withdrawal,
    TransferOut, // Giden havale
    TransferIn // Gelen havale
}
