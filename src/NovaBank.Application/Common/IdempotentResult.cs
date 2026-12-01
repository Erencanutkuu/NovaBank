namespace NovaBank.Application.Common;

// Replayed: işlem şimdi yapılmadı; aynı anahtarla daha önce verilen cevap döndü.
public sealed record IdempotentResult<T>(T Value, bool Replayed);
