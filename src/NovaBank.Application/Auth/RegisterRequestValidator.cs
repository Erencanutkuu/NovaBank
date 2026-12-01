using FluentValidation;
using NovaBank.Application.Customers;
using NovaBank.Domain.Customers;

namespace NovaBank.Application.Auth;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;

    public RegisterRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.FirstName).ValidName("Ad");
        RuleFor(x => x.LastName).ValidName("Soyad");
        RuleFor(x => x.Email).ValidEmail();

        // NIST/OWASP: uzunluk önemli; "büyük harf + rakam + sembol" gibi bileşim kuralı yok.
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Şifre zorunludur.")
            .MinimumLength(MinPasswordLength).WithMessage("Şifre en az 12 karakter olmalıdır.")
            .MaximumLength(MaxPasswordLength).WithMessage("Şifre en çok 128 karakter olabilir.")
            .Must((request, password) => !IsSameAsEmail(password, request.Email))
            .WithMessage("Şifre e-posta adresiyle aynı olamaz.");
    }

    private static bool IsSameAsEmail(string password, string? email) =>
        email is not null && Customer.NormalizeEmail(password) == Customer.NormalizeEmail(email);
}
