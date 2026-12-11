using FluentValidation;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Accounts;

public sealed class UpdateDailyLimitRequestValidator : AbstractValidator<UpdateDailyLimitRequest>
{
    public UpdateDailyLimitRequestValidator()
    {
        RuleFor(x => x.DailyOutgoingLimit)
            .Must(Account.IsValidTransactionAmount)
            .WithMessage("Günlük limit 0'dan büyük, en çok 1.000.000 ve en çok 2 ondalıklı olmalıdır.");
    }
}
