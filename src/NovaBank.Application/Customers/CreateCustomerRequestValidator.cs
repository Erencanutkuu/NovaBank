using FluentValidation;

namespace NovaBank.Application.Customers;

public sealed class CreateCustomerRequestValidator : AbstractValidator<CreateCustomerRequest>
{
    public CreateCustomerRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop; // Bir alanda ilk hatada dur; alan başına tek mesaj döner.

        RuleFor(x => x.FirstName).ValidName("Ad");
        RuleFor(x => x.LastName).ValidName("Soyad");
        RuleFor(x => x.Email).ValidEmail();
    }
}
