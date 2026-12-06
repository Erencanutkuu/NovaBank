namespace NovaBank.Application.Common;

// Idempotency-Key kayıtları. Tüm metotlar açık bir IUnitOfWork işlemi içinde çağrılır;
// böylece anahtar, para hareketiyle birlikte yazılır ya da birlikte geri alınır.
public interface IIdempotencyStore
{
    // Anahtarı bu işlem için ayırır; anahtar zaten varsa false döner.
    // Aynı anahtar başka bir işlemde henüz onaylanmamışsa, o işlem bitene kadar bekler.
    Task<bool> TryClaimAsync(string key, string requestHash, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IdempotencyEntry> GetAsync(string key, CancellationToken cancellationToken);

    // Başarılı cevabı anahtara yazar.
    Task CompleteAsync(string key, string responseJson, CancellationToken cancellationToken);

    // Saklama süresi dolmuş kayıtları tek sorguda siler ve silinen satır sayısını döner.
    Task<int> DeleteExpiredAsync(DateTimeOffset olderThan, CancellationToken cancellationToken);
}

public sealed record IdempotencyEntry(string RequestHash, string? ResponseJson);
