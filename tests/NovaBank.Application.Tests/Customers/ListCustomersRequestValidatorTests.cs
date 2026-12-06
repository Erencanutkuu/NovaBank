using NovaBank.Application.Customers;

namespace NovaBank.Application.Tests.Customers;

public sealed class ListCustomersRequestValidatorTests
{
    private static string[] Errors(ListCustomersRequest request, string property) =>
        new ListCustomersRequestValidator().Validate(request).Errors
            .Where(x => x.PropertyName == property)
            .Select(x => x.ErrorMessage)
            .ToArray();

    [Fact]
    public void Valid_WithoutOrWithQuery_Passes()
    {
        Assert.True(new ListCustomersRequestValidator().Validate(new ListCustomersRequest()).IsValid);
        Assert.True(new ListCustomersRequestValidator().Validate(new ListCustomersRequest(1, 20, "eren")).IsValid);
        Assert.True(new ListCustomersRequestValidator().Validate(new ListCustomersRequest(1, 20, new string('a', 100))).IsValid);
    }

    [Fact]
    public void Query_TooLongOrControlChar_IsRejected()
    {
        Assert.Equal(["Arama metni en çok 100 karakter olabilir."],
            Errors(new ListCustomersRequest(1, 20, new string('a', 101)), "Q"));
        Assert.Equal(["Arama metni geçersiz karakter içeriyor."],
            Errors(new ListCustomersRequest(1, 20, "eren\0utku"), "Q"));
    }

    [Fact]
    public void PageRules_AreEnforced()
    {
        Assert.Equal(["Sayfa 1 ile 1.000.000 arasında olmalıdır."], Errors(new ListCustomersRequest(0, 20), "Page"));
        Assert.Equal(["Sayfa boyutu 1 ile 100 arasında olmalıdır."], Errors(new ListCustomersRequest(1, 101), "PageSize"));
    }

    [Fact]
    public void NormalizedQuery_TrimsAndConvertsWhitespaceToNull()
    {
        Assert.Null(new ListCustomersRequest(1, 20, null).NormalizedQuery());
        Assert.Null(new ListCustomersRequest(1, 20, "   ").NormalizedQuery());
        Assert.Equal("eren", new ListCustomersRequest(1, 20, "  eren  ").NormalizedQuery());
    }
}
