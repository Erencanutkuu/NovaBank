namespace NovaBank.Infrastructure.Persistence;

// idempotency_keys tablosunun satırı. Okuma/yazma IdempotencyStore'daki SQL ile yapılır;
// sınıf yalnızca tablonun EF modeline (ve migration'a) girmesi için vardır.
public sealed class IdempotencyRecord
{
    public string Key { get; private set; } = null!;
    public string RequestHash { get; private set; } = null!;
    public string? ResponseJson { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private IdempotencyRecord() { }
}
