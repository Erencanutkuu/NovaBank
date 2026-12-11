using FluentValidation;

namespace NovaBank.Application.Customers;

public sealed class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
{
    public UpdateCustomerRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.FirstName).ValidName("Ad");
        RuleFor(x => x.LastName).ValidName("Soyad");
        RuleFor(x => x.Email).ValidEmail();
    }
}
