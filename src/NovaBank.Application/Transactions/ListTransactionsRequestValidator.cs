using FluentValidation;

namespace NovaBank.Application.Transactions;

public sealed class ListTransactionsRequestValidator : AbstractValidator<ListTransactionsRequest>
{
    public ListTransactionsRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Page)
            .InclusiveBetween(1, 1_000_000)
            .WithMessage("Sayfa 1 ile 1.000.000 arasında olmalıdır.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Sayfa boyutu 1 ile 100 arasında olmalıdır.");

        RuleFor(x => x.Type)
            .Must(ListTransactionsRequest.IsValidType)
            .WithMessage("İşlem türü Deposit, Withdrawal, TransferOut veya TransferIn olmalıdır.");

        When(x => x.From.HasValue && x.To.HasValue, () =>
        {
            RuleFor(x => x.From)
                .LessThanOrEqualTo(x => x.To)
                .WithMessage("Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        });
    }
}
