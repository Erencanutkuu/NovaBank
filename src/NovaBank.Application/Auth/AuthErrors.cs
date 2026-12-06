using NovaBank.Application.Constants;
using NovaBank.Application.Exceptions;

namespace NovaBank.Application.Auth;

public static class AuthErrors
{
    // Olmayan e-posta, yanlış şifre ve kilitli hesap aynı hatayı verir: e-postanın kayıtlı olduğu anlaşılmaz.
    public static BusinessException InvalidCredentials() =>
        new(ErrorCodes.InvalidCredentials, "E-posta veya şifre hatalı.");

    public static BusinessException Unauthenticated() =>
        new(ErrorCodes.Unauthenticated, "Oturum açmanız gerekiyor.");

    public static BusinessException InvalidCurrentPassword() =>
        new(ErrorCodes.InvalidCurrentPassword, "Mevcut şifre hatalı.");
}
