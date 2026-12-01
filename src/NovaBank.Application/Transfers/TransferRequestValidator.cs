using FluentValidation;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Transfers;

public sealed class TransferRequestValidator : AbstractValidator<TransferRequest>
{
    public TransferRequestValidator()
    {
        RuleFor(x => x.ToIban)
            .Must(iban => Iban.IsValid(TransferRequest.NormalizeIban(iban)))
            .WithMessage("Geçerli bir IBAN girin.");

        RuleFor(x => x.Amount)
            .Must(Account.IsValidTransactionAmount)
            .WithMessage("Tutar 0'dan büyük, en çok 1.000.000 ve en çok 2 ondalıklı olmalıdır.");

        // Baştaki/sondaki boşluklar saklanmadığı için sayılmaz.
        RuleFor(x => x.Description)
            .Must(description => (description?.Trim().Length ?? 0) <= Account.MaxDescriptionLength)
            .WithMessage("Açıklama en çok 140 karakter olabilir.");
    }
}
