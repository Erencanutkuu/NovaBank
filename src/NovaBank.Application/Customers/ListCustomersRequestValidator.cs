using FluentValidation;

namespace NovaBank.Application.Customers;

public sealed class ListCustomersRequestValidator : AbstractValidator<ListCustomersRequest>
{
    public ListCustomersRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Page)
            .InclusiveBetween(1, 1_000_000)
            .WithMessage("Sayfa 1 ile 1.000.000 arasında olmalıdır.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Sayfa boyutu 1 ile 100 arasında olmalıdır.");

        When(x => !string.IsNullOrEmpty(x.Q), () =>
        {
            RuleFor(x => x.Q!)
                .MaximumLength(100).WithMessage("Arama metni en çok 100 karakter olabilir.")
                .Must(q => !q.Any(char.IsControl)).WithMessage("Arama metni geçersiz karakter içeriyor.");
        });
    }
}
