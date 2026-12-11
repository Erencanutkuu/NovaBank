using NovaBank.Domain.Accounts;

namespace NovaBank.Domain.Tests;

public sealed class AccountTests
{
    private static readonly DateTimeOffset OpenedAt = new(2026, 11, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Open_StartsOpenWithZeroBalance()
    {
        var customerId = Guid.NewGuid();

        var account = Account.Open(customerId, Currency.USD, OpenedAt);

        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.Equal(customerId, account.CustomerId);
        Assert.Equal(Currency.USD, account.Currency);
        Assert.Equal(0m, account.Balance);
        Assert.Equal(AccountStatus.Open, account.Status);
        Assert.Equal(OpenedAt, account.OpenedAt);
        Assert.Null(account.ClosedAt);
        Assert.True(Iban.IsValid(account.Iban.Value));
    }

    [Fact]
    public void Close_ClosesOpenAccount()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);

        Assert.True(account.Close(OpenedAt.AddDays(1)));

        Assert.Equal(AccountStatus.Closed, account.Status);
        Assert.Equal(OpenedAt.AddDays(1), account.ClosedAt);
    }

    [Fact]
    public void Close_WhenAlreadyClosed_ReturnsFalseAndKeepsFirstDate()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Close(OpenedAt.AddDays(1));

        Assert.False(account.Close(OpenedAt.AddDays(2)));

        Assert.Equal(OpenedAt.AddDays(1), account.ClosedAt);
    }

    [Fact]
    public void Deposit_IncreasesBalanceAndRecordsTransaction()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Deposit(100m, OpenedAt);

        var transaction = account.Deposit(50.25m, OpenedAt.AddDays(1));

        Assert.NotNull(transaction);
        Assert.Equal(150.25m, account.Balance);
        Assert.NotEqual(Guid.Empty, transaction.Id);
        Assert.Equal(account.Id, transaction.AccountId);
        Assert.Equal(AccountTransactionType.Deposit, transaction.Type);
        Assert.Equal(50.25m, transaction.Amount);
        Assert.Equal(150.25m, transaction.BalanceAfter);
        Assert.Equal(OpenedAt.AddDays(1), transaction.CreatedAt);
    }

    [Theory]
    [InlineData(30.10, 69.90)]
    [InlineData(100, 0)] // Bakiyenin tamamı çekilebilir.
    public void Withdraw_DecreasesBalanceAndRecordsTransaction(decimal amount, decimal expectedBalance)
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Deposit(100m, OpenedAt);

        var transaction = account.Withdraw(amount, OpenedAt.AddDays(1));

        Assert.NotNull(transaction);
        Assert.Equal(expectedBalance, account.Balance);
        Assert.Equal(account.Id, transaction.AccountId);
        Assert.Equal(AccountTransactionType.Withdrawal, transaction.Type);
        Assert.Equal(amount, transaction.Amount); // Çekmede de tutar artıdır; yönü Type belirtir.
        Assert.Equal(expectedBalance, transaction.BalanceAfter);
        Assert.Equal(OpenedAt.AddDays(1), transaction.CreatedAt);
    }

    [Fact]
    public void Withdraw_MoreThanBalance_ReturnsNullAndKeepsBalance()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Deposit(100m, OpenedAt);

        Assert.Null(account.Withdraw(100.01m, OpenedAt));

        Assert.Equal(100m, account.Balance);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.001)]
    [InlineData(1000000.01)]
    public void Transactions_WithInvalidAmount_Throw(decimal amount)
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Deposit(100m, OpenedAt);

        Assert.Throws<ArgumentOutOfRangeException>(() => account.Deposit(amount, OpenedAt));
        Assert.Throws<ArgumentOutOfRangeException>(() => account.Withdraw(amount, OpenedAt));

        Assert.Equal(100m, account.Balance);
    }

    [Fact]
    public void Deposit_AcceptsMaximumAmount()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);

        account.Deposit(1_000_000m, OpenedAt);

        Assert.Equal(1_000_000m, account.Balance);
    }

    [Fact]
    public void Deposit_UpToMaxBalance_Succeeds()
    {
        var account = AccountWithBalance(Account.MaxBalance - 1_000_000m);

        var transaction = account.Deposit(1_000_000m, OpenedAt);

        Assert.NotNull(transaction);
        Assert.Equal(999_999_999_999.99m, account.Balance);
        Assert.Equal(account.Balance, transaction.BalanceAfter);
    }

    [Fact]
    public void Deposit_PastMaxBalance_ReturnsNullAndKeepsBalance()
    {
        var account = AccountWithBalance(Account.MaxBalance);

        Assert.Null(account.Deposit(0.01m, OpenedAt));

        Assert.Equal(Account.MaxBalance, account.Balance);
    }

    [Fact]
    public void Transactions_OnClosedAccount_Throw()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Close(OpenedAt);

        Assert.Throws<InvalidOperationException>(() => account.Deposit(1m, OpenedAt));
        Assert.Throws<InvalidOperationException>(() => account.Withdraw(1m, OpenedAt));
    }

    [Fact]
    public void Close_WithBalance_ThrowsAndStaysOpen()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Deposit(0.01m, OpenedAt);

        Assert.Throws<InvalidOperationException>(() => account.Close(OpenedAt));

        Assert.Equal(AccountStatus.Open, account.Status);
        Assert.Null(account.ClosedAt);
    }

    [Fact]
    public void TransferTo_MovesMoneyAndCreatesLinkedPair()
    {
        var from = AccountWithBalance(100m);
        var to = AccountWithBalance(0m);

        var result = from.TransferTo(to, 30.50m, "Kira", OpenedAt);

        Assert.Equal(TransferStatus.Succeeded, result.Status);
        Assert.Equal(69.50m, from.Balance);
        Assert.Equal(30.50m, to.Balance);

        var outgoing = result.Outgoing!;
        var incoming = result.Incoming!;
        Assert.Equal(AccountTransactionType.TransferOut, outgoing.Type);
        Assert.Equal(AccountTransactionType.TransferIn, incoming.Type);
        Assert.NotNull(outgoing.TransferId);
        Assert.NotEqual(Guid.Empty, outgoing.TransferId);
        Assert.Equal(outgoing.TransferId, incoming.TransferId);
        Assert.NotEqual(outgoing.Id, incoming.Id);
        Assert.Equal(from.Id, outgoing.AccountId);
        Assert.Equal(to.Id, incoming.AccountId);
        Assert.Equal(to.Iban, outgoing.CounterpartyIban);
        Assert.Equal(from.Iban, incoming.CounterpartyIban);
        Assert.Equal(30.50m, outgoing.Amount);
        Assert.Equal(30.50m, incoming.Amount);
        Assert.Equal(69.50m, outgoing.BalanceAfter);
        Assert.Equal(30.50m, incoming.BalanceAfter);
        Assert.Equal("Kira", outgoing.Description);
        Assert.Equal("Kira", incoming.Description);
        Assert.Equal(OpenedAt, outgoing.CreatedAt);
        Assert.Equal(OpenedAt, incoming.CreatedAt);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(" Kira ", "Kira")]
    public void TransferTo_NormalizesDescription(string? description, string? expected)
    {
        var result = AccountWithBalance(10m).TransferTo(AccountWithBalance(0m), 1m, description, OpenedAt);

        Assert.Equal(expected, result.Outgoing!.Description);
        Assert.Equal(expected, result.Incoming!.Description);
    }

    [Fact]
    public void TransferTo_DescriptionAtLimit_Succeeds()
    {
        var description = new string('a', Account.MaxDescriptionLength);

        var result = AccountWithBalance(10m).TransferTo(AccountWithBalance(0m), 1m, description, OpenedAt);

        Assert.Equal(description, result.Outgoing!.Description);
    }

    [Fact]
    public void TransferTo_ForNormalDeposits_LeavesTransferFieldsEmpty()
    {
        var deposit = AccountWithBalance(0m).Deposit(1m, OpenedAt)!;

        Assert.Null(deposit.TransferId);
        Assert.Null(deposit.CounterpartyIban);
        Assert.Null(deposit.Description);
    }

    [Fact]
    public void TransferTo_MoreThanBalance_ReturnsInsufficientAndChangesNothing()
    {
        var from = AccountWithBalance(100m);
        var to = AccountWithBalance(5m);

        var result = from.TransferTo(to, 100.01m, null, OpenedAt);

        Assert.Equal(TransferStatus.InsufficientBalance, result.Status);
        Assert.Null(result.Outgoing);
        Assert.Null(result.Incoming);
        Assert.Equal(100m, from.Balance);
        Assert.Equal(5m, to.Balance);
    }

    [Fact]
    public void TransferTo_WholeBalance_Succeeds()
    {
        var from = AccountWithBalance(100m);

        var result = from.TransferTo(AccountWithBalance(0m), 100m, null, OpenedAt);

        Assert.Equal(TransferStatus.Succeeded, result.Status);
        Assert.Equal(0m, from.Balance);
    }

    [Fact]
    public void TransferTo_PastReceiverMaxBalance_ReturnsMaxBalanceExceededAndChangesNothing()
    {
        var from = AccountWithBalance(100m);
        var to = AccountWithBalance(Account.MaxBalance - 0.99m);

        var result = from.TransferTo(to, 1m, null, OpenedAt);

        Assert.Equal(TransferStatus.MaxBalanceExceeded, result.Status);
        Assert.Null(result.Outgoing);
        Assert.Equal(100m, from.Balance);
        Assert.Equal(Account.MaxBalance - 0.99m, to.Balance);
    }

    [Fact]
    public void TransferTo_UpToReceiverMaxBalance_Succeeds()
    {
        var to = AccountWithBalance(Account.MaxBalance - 1m);

        var result = AccountWithBalance(100m).TransferTo(to, 1m, null, OpenedAt);

        Assert.Equal(TransferStatus.Succeeded, result.Status);
        Assert.Equal(Account.MaxBalance, to.Balance);
    }

    [Fact]
    public void TransferTo_ClosedSenderOrReceiver_Throws()
    {
        var closed = AccountWithBalance(0m);
        closed.Close(OpenedAt);
        var open = AccountWithBalance(100m);

        Assert.Throws<InvalidOperationException>(() => open.TransferTo(closed, 1m, null, OpenedAt));
        Assert.Throws<InvalidOperationException>(() => closed.TransferTo(open, 1m, null, OpenedAt));
        Assert.Equal(100m, open.Balance);
    }

    [Fact]
    public void TransferTo_SameAccount_Throws()
    {
        var account = AccountWithBalance(100m);

        Assert.Throws<InvalidOperationException>(() => account.TransferTo(account, 1m, null, OpenedAt));
        Assert.Equal(100m, account.Balance);
    }

    [Fact]
    public void TransferTo_DifferentCurrency_Throws()
    {
        var from = AccountWithBalance(100m);
        var to = AccountWithBalance(0m, Currency.USD);

        Assert.Throws<InvalidOperationException>(() => from.TransferTo(to, 1m, null, OpenedAt));
        Assert.Equal(100m, from.Balance);
        Assert.Equal(0m, to.Balance);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("1000000.01")]
    public void TransferTo_InvalidAmount_Throws(string amount)
    {
        var from = AccountWithBalance(2_000_000m);

        Assert.Throws<ArgumentOutOfRangeException>(() => from.TransferTo(
            AccountWithBalance(0m), decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), null, OpenedAt));
        Assert.Equal(2_000_000m, from.Balance);
    }

    [Fact]
    public void TransferTo_DescriptionTooLong_Throws()
    {
        var from = AccountWithBalance(100m);

        Assert.Throws<ArgumentOutOfRangeException>(() => from.TransferTo(
            AccountWithBalance(0m), 1m, new string('a', Account.MaxDescriptionLength + 1), OpenedAt));
        Assert.Equal(100m, from.Balance);
    }

    [Fact]
    public void Open_SetsDefaultDailyOutgoingLimit()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);

        Assert.Equal(Account.DefaultDailyOutgoingLimit, account.DailyOutgoingLimit);
    }

    [Fact]
    public void SetDailyOutgoingLimit_UpdatesLimit()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);

        account.SetDailyOutgoingLimit(25_000.50m);

        Assert.Equal(25_000.50m, account.DailyOutgoingLimit);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-10")]
    [InlineData("10.001")]
    [InlineData("1000000.01")]
    public void SetDailyOutgoingLimit_InvalidAmount_Throws(string raw)
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        var amount = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => account.SetDailyOutgoingLimit(amount));
    }

    [Fact]
    public void SetDailyOutgoingLimit_OnClosedAccount_Throws()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Close(OpenedAt);

        Assert.Throws<InvalidOperationException>(() => account.SetDailyOutgoingLimit(5_000m));
    }

    [Fact]
    public void FreezeAndUnfreeze_TransitionsBetweenOpenAndFrozen()
    {
        var account = AccountWithBalance(500m);

        Assert.True(account.Freeze());
        Assert.Equal(AccountStatus.Frozen, account.Status);
        Assert.False(account.Freeze()); // Zaten dondurulmuş.

        Assert.True(account.Unfreeze());
        Assert.Equal(AccountStatus.Open, account.Status);
        Assert.False(account.Unfreeze()); // Zaten açık.
    }

    [Fact]
    public void FreezeOrUnfreeze_OnClosedAccount_Throws()
    {
        var account = Account.Open(Guid.NewGuid(), Currency.TRY, OpenedAt);
        account.Close(OpenedAt);

        Assert.Throws<InvalidOperationException>(() => account.Freeze());
        Assert.Throws<InvalidOperationException>(() => account.Unfreeze());
    }

    [Fact]
    public void FrozenAccount_RejectsMoneyMovesAndLimitChanges()
    {
        var from = AccountWithBalance(500m);
        var to = AccountWithBalance(0m);
        from.Freeze();

        Assert.Throws<InvalidOperationException>(() => from.Deposit(10m, OpenedAt));
        Assert.Throws<InvalidOperationException>(() => from.Withdraw(10m, OpenedAt));
        Assert.Throws<InvalidOperationException>(() => from.TransferTo(to, 10m, null, OpenedAt));
        Assert.Throws<InvalidOperationException>(() => from.SetDailyOutgoingLimit(1_000m));
    }

    // Bakiyeyi sınıra getirmek için milyonlarca yatırım yapmak yerine doğrudan ayarlar.
    private static Account AccountWithBalance(decimal balance, Currency currency = Currency.TRY)
    {
        var account = Account.Open(Guid.NewGuid(), currency, OpenedAt);
        typeof(Account).GetProperty(nameof(Account.Balance))!.SetValue(account, balance);
        return account;
    }
}
