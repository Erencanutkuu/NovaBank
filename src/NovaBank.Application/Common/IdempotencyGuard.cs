using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NovaBank.Application.Common;

// Para hareketlerinin aynı istekle ikinci kez yapılmasını önler.
// Anahtarlar kullanıcıya özeldir: farklı kullanıcıların aynı anahtarı birbirini etkilemez
// ve kimse başkasının anahtarıyla onun cevabını alamaz.
public sealed class IdempotencyGuard(IIdempotencyStore store, ICurrentUser currentUser, TimeProvider timeProvider)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // İsteğin parmak izi. Aynı anlamdaki istekler (ör. 100 ve 100.00) aynı sonucu verir.
    public static string Hash(string operation, Guid accountId, params string?[] parts)
    {
        var text = string.Join('|', new[] { operation, accountId.ToString() }.Concat(parts.Select(x => x ?? "")));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    public static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    // Anahtar yeniyse null döner ve işlem yapılmalıdır. Aynı istek daha önce yapıldıysa kayıtlı cevabı döner.
    public async Task<IdempotentResult<T>?> ClaimAsync<T>(string key, string requestHash, CancellationToken cancellationToken)
    {
        key = StorageKey(key);

        if (await store.TryClaimAsync(key, requestHash, timeProvider.GetUtcNow(), cancellationToken))
        {
            return null;
        }

        var entry = await store.GetAsync(key, cancellationToken);

        if (entry.RequestHash != requestHash)
        {
            throw IdempotencyErrors.Reused();
        }

        // Anahtar yalnızca cevapla birlikte onaylanır; cevapsız kayıt görmek programlama hatasıdır.
        var json = entry.ResponseJson
            ?? throw new InvalidOperationException("Idempotency kaydının cevabı yok.");

        return new IdempotentResult<T>(JsonSerializer.Deserialize<T>(json, JsonOptions)!, Replayed: true);
    }

    public Task CompleteAsync<T>(string key, T response, CancellationToken cancellationToken) =>
        store.CompleteAsync(StorageKey(key), JsonSerializer.Serialize(response, JsonOptions), cancellationToken);

    private string StorageKey(string key) => $"{currentUser.UserId:N}:{key}";
}
