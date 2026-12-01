using FluentValidation;

namespace NovaBank.Application.Auth;

// Yalnız boşluk kontrolü: biçimi bozuk e-posta da "E-posta veya şifre hatalı." alır.
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("E-posta zorunludur.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Şifre zorunludur.");
    }
}
