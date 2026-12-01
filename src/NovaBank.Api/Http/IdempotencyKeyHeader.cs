using FluentValidation;
using FluentValidation.Results;

namespace NovaBank.Api.Http;

// Para hareketi isteklerinde zorunlu Idempotency-Key başlığı.
public static class IdempotencyKeyHeader
{
    public const string Name = "Idempotency-Key";
    public const string ReplayedName = "Idempotent-Replayed";
    public const int MaxLength = 100; // idempotency_keys.key sütunuyla aynı.

    // Geçerliyse anahtarı döner; değilse alan hatasıyla 400 üretecek ValidationException fırlatır.
    public static string Validate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw Invalid("Idempotency-Key başlığı zorunludur.");
        }

        // Boşluk ve ASCII dışı karakterler kabul edilmez (0x21 '!' ile 0x7E '~' arası).
        if (value.Length > MaxLength || value.Any(c => c is < '!' or > '~'))
        {
            throw Invalid("Idempotency-Key en çok 100 karakter olmalı ve yalnızca harf, rakam ve işaret içermelidir.");
        }

        return value;
    }

    private static ValidationException Invalid(string message) =>
        new([new ValidationFailure(Name, message)]);
}
