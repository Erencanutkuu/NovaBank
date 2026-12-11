namespace NovaBank.Domain.Accounts;

public sealed class Account
{
    public const decimal MaxTransactionAmount = 1_000_000m;
    public const decimal DefaultDailyOutgoingLimit = MaxTransactionAmount;
    public const int AmountScale = 2; // Kuruş: en çok 2 ondalık.

    // Veritabanı (numeric(18,2)) taşmasın ve ekrandaki sayılar kuruşu kaybetmesin diye üst sınır.
    public const decimal MaxBalance = 999_999_999_999.99m;

    public const int MaxDescriptionLength = 140; // Havale açıklaması

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Iban Iban { get; private set; } = null!;
    public Currency Currency { get; private set; }
    public decimal Balance { get; private set; }
    public decimal DailyOutgoingLimit { get; private set; } // Günlük (UTC) para çekme + giden havale üst sınırı.
    public AccountStatus Status { get; private set; }
    public DateTimeOffset OpenedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    private Account() { } // EF Core ve Open metodu kullanır.

    public static Account Open(Guid customerId, Currency currency, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        CustomerId = customerId,
        Iban = Iban.Generate(),
        Currency = currency,
        Balance = 0m,
        DailyOutgoingLimit = DefaultDailyOutgoingLimit,
        Status = AccountStatus.Open,
        OpenedAt = now
    };

    // Hesap zaten kapalıysa hiçbir şeyi değiştirmeden false döner.
    public bool Close(DateTimeOffset now)
    {
        if (Status == AccountStatus.Closed)
        {
            return false;
        }

        if (Balance != 0m)
        {
            throw new InvalidOperationException("Bakiyesi olan hesap kapatılamaz.");
        }

        Status = AccountStatus.Closed;
        ClosedAt = now;
        return true;
    }

    // Hesap zaten dondurulmuşsa false döner; kapalı hesap dondurulamaz.
    public bool Freeze()
    {
        if (Status == AccountStatus.Closed)
        {
            throw new InvalidOperationException("Kapalı hesap dondurulamaz.");
        }

        if (Status == AccountStatus.Frozen)
        {
            return false;
        }

        Status = AccountStatus.Frozen;
        return true;
    }

    // Hesap zaten açıksa false döner; kapalı hesabın kilidi açılamaz.
    public bool Unfreeze()
    {
        if (Status == AccountStatus.Closed)
        {
            throw new InvalidOperationException("Kapalı hesabın kilidi açılamaz.");
        }

        if (Status == AccountStatus.Open)
        {
            return false;
        }

        Status = AccountStatus.Open;
        return true;
    }

    public static bool IsValidTransactionAmount(decimal amount) =>
        amount is > 0m and <= MaxTransactionAmount && decimal.Round(amount, AmountScale) == amount;

    public void SetDailyOutgoingLimit(decimal limit)
    {
        if (Status != AccountStatus.Open)
        {
            throw new InvalidOperationException("Yalnızca açık hesabın günlük limiti değiştirilebilir.");
        }

        if (!IsValidTransactionAmount(limit))
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "Geçersiz günlük limit.");
        }

        DailyOutgoingLimit = limit;
    }

    // Bakiye üst sınırı aşılacaksa hiçbir şeyi değiştirmeden null döner.
    public AccountTransaction? Deposit(decimal amount, DateTimeOffset now)
    {
        EnsureCanMove(amount);

        if (amount > MaxBalance - Balance)
        {
            return null;
        }

        Balance += amount;
        return AccountTransaction.Create(this, AccountTransactionType.Deposit, amount, now);
    }

    // Bakiye yetmezse hiçbir şeyi değiştirmeden null döner.
    public AccountTransaction? Withdraw(decimal amount, DateTimeOffset now)
    {
        EnsureCanMove(amount);

        if (amount > Balance)
        {
            return null;
        }

        Balance -= amount;
        return AccountTransaction.Create(this, AccountTransactionType.Withdrawal, amount, now);
    }

    // Bu hesaptan "to" hesabına havale. Bakiye yetmezse veya alıcı üst sınırı aşacaksa
    // hiçbir şeyi değiştirmeden nedeni döner.
    public TransferResult TransferTo(Account to, decimal amount, string? description, DateTimeOffset now)
    {
        EnsureCanMove(amount);
        to.EnsureCanMove(amount);

        if (to.Id == Id)
        {
            throw new InvalidOperationException("Aynı hesaba havale yapılamaz.");
        }

        if (to.Currency != Currency)
        {
            throw new InvalidOperationException("Farklı para birimindeki hesaba havale yapılamaz.");
        }

        description = NormalizeDescription(description);

        if (amount > Balance)
        {
            return TransferResult.Rejected(TransferStatus.InsufficientBalance);
        }

        if (amount > MaxBalance - to.Balance)
        {
            return TransferResult.Rejected(TransferStatus.MaxBalanceExceeded);
        }

        Balance -= amount;
        to.Balance += amount;

        var transferId = Guid.NewGuid();
        return new TransferResult(
            TransferStatus.Succeeded,
            AccountTransaction.Create(
                this, AccountTransactionType.TransferOut, amount, now, transferId, to.Iban, description),
            AccountTransaction.Create(
                to, AccountTransactionType.TransferIn, amount, now, transferId, Iban, description));
    }

    // Boş açıklama hiç yazılmamış sayılır; baştaki/sondaki boşluklar atılır.
    public static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();

        if (trimmed is { Length: > MaxDescriptionLength })
        {
            throw new ArgumentOutOfRangeException(nameof(description), "Açıklama çok uzun.");
        }

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    // Servis ve validator bunları önceden kontrol eder; buraya takılmak programlama hatasıdır.
    private void EnsureCanMove(decimal amount)
    {
        if (Status != AccountStatus.Open)
        {
            throw new InvalidOperationException("Yalnızca açık hesapta para hareketi yapılabilir.");
        }

        if (!IsValidTransactionAmount(amount))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Geçersiz tutar.");
        }
    }
}
