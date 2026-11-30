using NovaBank.Application.Constants;
using NovaBank.Application.Exceptions;

namespace NovaBank.Application.Common;

public static class IdempotencyErrors
{
    public static BusinessException Reused() =>
        new(ErrorCodes.IdempotencyKeyReused, "Bu Idempotency-Key farklı bir istekte kullanılmış.");
}
