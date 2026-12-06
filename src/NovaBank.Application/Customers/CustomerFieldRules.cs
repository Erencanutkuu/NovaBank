using FluentValidation;

namespace NovaBank.Application.Customers;

// Müşteri açma ve kayıt olma aynı ad/soyad/e-posta kurallarını kullanır.
public static class CustomerFieldRules
{
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule, string label) =>
        rule
            .NotEmpty().WithMessage($"{label} zorunludur.")
            .MaximumLength(100).WithMessage($"{label} en çok 100 karakter olabilir.")
            .Must(HasNoControlCharacter).WithMessage($"{label} geçersiz karakter içeriyor.");

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("E-posta zorunludur.")
            .MaximumLength(254).WithMessage("E-posta en çok 254 karakter olabilir.")
            .EmailAddress().WithMessage("E-posta biçimi geçersiz.")
            .Must(email => !email.Trim().Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            .WithMessage("E-posta biçimi geçersiz.");

    // PostgreSQL metin alanı NUL karakterini kabul etmez.
    private static bool HasNoControlCharacter(string value) => !value.Any(char.IsControl);
}
