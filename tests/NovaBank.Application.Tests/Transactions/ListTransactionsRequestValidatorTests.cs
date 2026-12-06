using NovaBank.Application.Transactions;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Tests.Transactions;

public sealed class ListTransactionsRequestValidatorTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day2 = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    private static string[] Errors(ListTransactionsRequest request, string property) =>
        new ListTransactionsRequestValidator().Validate(request).Errors
            .Where(x => x.PropertyName == property)
            .Select(x => x.ErrorMessage)
            .ToArray();

    [Theory]
    [InlineData(null)]
    [InlineData("Deposit")]
    [InlineData("Withdrawal")]
    [InlineData("TransferOut")]
    [InlineData("TransferIn")]
    public void ValidTypes_Pass(string? type)
    {
        var request = new ListTransactionsRequest(1, 20, type, Day1, Day2);

        Assert.True(new ListTransactionsRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("deposit")]
    [InlineData("0")]
    [InlineData("Unknown")]
    public void InvalidType_IsRejected(string type)
    {
        Assert.Equal(
            ["İşlem türü Deposit, Withdrawal, TransferOut veya TransferIn olmalıdır."],
            Errors(new ListTransactionsRequest(1, 20, type), "Type"));
    }

    [Fact]
    public void FromAfterTo_IsRejected()
    {
        var request = new ListTransactionsRequest(1, 20, null, Day2, Day1);

        Assert.Equal(["Başlangıç tarihi bitiş tarihinden sonra olamaz."], Errors(request, "From"));
    }

    [Fact]
    public void ToFilter_ParsesValidType()
    {
        var filter = new ListTransactionsRequest(1, 20, "TransferOut", Day1, Day2).ToFilter();

        Assert.Equal(AccountTransactionType.TransferOut, filter.Type);
        Assert.Equal(Day1, filter.From);
        Assert.Equal(Day2, filter.To);
    }
}
