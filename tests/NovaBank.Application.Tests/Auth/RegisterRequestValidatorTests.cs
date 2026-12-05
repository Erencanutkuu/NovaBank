using NovaBank.Application.Auth;

namespace NovaBank.Application.Tests.Auth;

public sealed class RegisterRequestValidatorTests
{
    private const string ValidPassword = "dogru-bir-sifre";

    private static string[] Errors(RegisterRequest request, string property) =>
        new RegisterRequestValidator().Validate(request).Errors
            .Where(x => x.PropertyName == property).Select(x => x.ErrorMessage).ToArray();

    private static RegisterRequest WithPassword(string? password, string email = "eren@example.com") =>
        new("Eren", "Utku", email, password!);

    [Fact]
    public void Valid_HasNoErrors()
    {
        Assert.True(new RegisterRequestValidator().Validate(WithPassword(ValidPassword)).IsValid);
    }

    [Theory]
    [InlineData(null, "Şifre zorunludur.")]
    [InlineData("", "Şifre zorunludur.")]
    [InlineData("12345678901", "Şifre en az 12 karakter olmalıdır.")]
    public void Password_TooShortOrMissing(string? password, string message)
    {
        Assert.Equal([message], Errors(WithPassword(password), "Password"));
    }

    [Fact]
    public void Password_LengthBoundaries()
    {
        Assert.Empty(Errors(WithPassword(new string('a', 12)), "Password"));
        Assert.Empty(Errors(WithPassword(new string('a', 128)), "Password"));
        Assert.Equal(["Şifre en çok 128 karakter olabilir."], Errors(WithPassword(new string('a', 129)), "Password"));
    }

    [Theory]
    [InlineData("uzun-eposta@example.com")]
    [InlineData("UZUN-EPOSTA@example.com")]
    [InlineData(" uzun-eposta@example.com ")]
    public void Password_SameAsEmail_IsRejected(string password)
    {
        Assert.Equal(["Şifre e-posta adresiyle aynı olamaz."],
            Errors(WithPassword(password, "Uzun-Eposta@Example.com"), "Password"));
    }

    [Fact]
    public void NameAndEmail_UseCustomerRules()
    {
        var request = new RegisterRequest("", new string('a', 101), "eposta-degil", ValidPassword);

        Assert.Equal(["Ad zorunludur."], Errors(request, "FirstName"));
        Assert.Equal(["Soyad en çok 100 karakter olabilir."], Errors(request, "LastName"));
        Assert.Equal(["E-posta biçimi geçersiz."], Errors(request, "Email"));
    }

    [Fact]
    public void Login_RequiresBothFields()
    {
        var result = new LoginRequestValidator().Validate(new LoginRequest(null, ""));

        Assert.Contains(result.Errors, x => x.PropertyName == "Email" && x.ErrorMessage == "E-posta zorunludur.");
        Assert.Contains(result.Errors, x => x.PropertyName == "Password" && x.ErrorMessage == "Şifre zorunludur.");
    }

    [Fact]
    public void Login_LengthBoundaries()
    {
        var validator = new LoginRequestValidator();

        Assert.True(validator.Validate(new LoginRequest(new string('a', 254), new string('b', 128))).IsValid);

        var result = validator.Validate(new LoginRequest(new string('a', 255), new string('b', 129)));
        Assert.Contains(result.Errors, x => x.PropertyName == "Email" && x.ErrorMessage == "E-posta en çok 254 karakter olabilir.");
        Assert.Contains(result.Errors, x => x.PropertyName == "Password" && x.ErrorMessage == "Şifre en çok 128 karakter olabilir.");
    }
}
