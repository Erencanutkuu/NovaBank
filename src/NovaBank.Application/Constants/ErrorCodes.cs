namespace NovaBank.Application.Constants;

public static class ErrorCodes
{
    public const string ValidationFailed = "7000";
    public const string UserNotFound = "7231";
    public const string CustomerNotFound = "7232";
    public const string EmailAlreadyExists = "7233";
    public const string InvalidCredentials = "7234";
    public const string TooManyRequests = "7235";
    public const string Unauthenticated = "7236";
    public const string Forbidden = "7237";
    public const string CsrfFailed = "7238";
    public const string InvalidCurrentPassword = "7239";
    public const string InsufficientBalance = "7555";
    public const string AccountClosed = "7556";
    public const string AccountNotFound = "7557";
    public const string AccountHasBalance = "7558";
    public const string MaxBalanceExceeded = "7559";
    public const string RecipientNotFound = "7560";
    public const string SameAccountTransfer = "7561";
    public const string CurrencyMismatch = "7562";
    public const string IdempotencyKeyReused = "7563";
    public const string DailyLimitExceeded = "7564";
    public const string AccountFrozen = "7565";
    public const string UnexpectedError = "9000";
}
