using NovaBank.Application.Transfers;
using NovaBank.Domain.Accounts;

namespace NovaBank.Application.Tests.Transfers;

public sealed class TransferRequestValidatorTests
{
    private const string IbanMessage = "Geçerli bir IBAN girin.";
    private const string AmountMessage = "Tutar 0'dan büyük, en çok 1.000.000 ve en çok 2 ondalıklı olmalıdır.";
    private const string DescriptionMessage = "Açıklama en çok 140 karakter olabilir.";

    private static readonly string ValidIban = Iban.Generate().Value;

    private static string[] Errors(TransferRequest request, string property) =>
        new TransferRequestValidator().Validate(request).Errors
            .Where(x => x.PropertyName == property).Select(x => x.ErrorMessage).ToArray();

    [Fact]
    public void Valid_HasNoErrors()
    {
        Assert.True(new TransferRequestValidator().Validate(new TransferRequest(ValidIban, 10m, "Kira")).IsValid);
        Assert.True(new TransferRequestValidator().Validate(new TransferRequest(ValidIban, 10m, null)).IsValid);
    }

    [Fact]
    public void Iban_WithSpacesAndLowercase_IsValid()
    {
        var spaced = string.Join(' ', ValidIban.Chunk(4).Select(x => new string(x))).ToLowerInvariant();

        Assert.Empty(Errors(new TransferRequest(spaced, 10m, null), "ToIban"));
        Assert.Equal(ValidIban, TransferRequest.NormalizeIban(spaced));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("TR00")]
    [InlineData("DE89370400440532013000")]
    public void Iban_Invalid(string? iban)
    {
        Assert.Equal([IbanMessage], Errors(new TransferRequest(iban, 10m, null), "ToIban"));
    }

    [Fact]
    public void Iban_WrongCheckDigits_IsInvalid()
    {
        var digits = int.Parse(ValidIban[2..4]);
        var wrong = $"TR{(digits + 1) % 100:00}{ValidIban[4..]}";

        Assert.Equal([IbanMessage], Errors(new TransferRequest(wrong, 10m, null), "ToIban"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("1000000.01")]
    public void Amount_Invalid(string amount)
    {
        var request = new TransferRequest(ValidIban, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), null);

        Assert.Equal([AmountMessage], Errors(request, "Amount"));
    }

    [Fact]
    public void Description_Boundaries()
    {
        Assert.Empty(Errors(new TransferRequest(ValidIban, 1m, new string('a', 140)), "Description"));
        Assert.Empty(Errors(new TransferRequest(ValidIban, 1m, "  " + new string('a', 140) + "  "), "Description"));
        Assert.Equal([DescriptionMessage], Errors(new TransferRequest(ValidIban, 1m, new string('a', 141)), "Description"));
    }
}
