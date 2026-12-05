using FluentValidation;

namespace NovaBank.Application.Auth;

// Yalnız boşluk ve üst sınır kontrolü: biçimi bozuk e-posta da "E-posta veya şifre hatalı." alır.
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(254).WithMessage("E-posta en çok 254 karakter olabilir.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Şifre zorunludur.")
            .MaximumLength(RegisterRequestValidator.MaxPasswordLength).WithMessage("Şifre en çok 128 karakter olabilir.");
    }
}
