using FluentValidation;

namespace NovaBank.Application.Auth;

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Mevcut şifre zorunludur.")
            .MaximumLength(RegisterRequestValidator.MaxPasswordLength).WithMessage("Şifre en çok 128 karakter olabilir.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Yeni şifre zorunludur.")
            .MinimumLength(RegisterRequestValidator.MinPasswordLength).WithMessage("Şifre en az 12 karakter olmalıdır.")
            .MaximumLength(RegisterRequestValidator.MaxPasswordLength).WithMessage("Şifre en çok 128 karakter olabilir.")
            .Must((request, newPassword) => newPassword != request.CurrentPassword)
            .WithMessage("Yeni şifre mevcut şifreyle aynı olamaz.");
    }
}
