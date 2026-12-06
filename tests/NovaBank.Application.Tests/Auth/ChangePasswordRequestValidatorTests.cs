using NovaBank.Application.Auth;

namespace NovaBank.Application.Tests.Auth;

public sealed class ChangePasswordRequestValidatorTests
{
    private static string[] Errors(ChangePasswordRequest request, string property) =>
        new ChangePasswordRequestValidator().Validate(request).Errors
            .Where(x => x.PropertyName == property)
            .Select(x => x.ErrorMessage)
            .ToArray();

    [Fact]
    public void Valid_HasNoErrors()
    {
        var request = new ChangePasswordRequest("eski-sifre-123", "yeni-sifre-456");

        Assert.True(new ChangePasswordRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void CurrentPassword_MissingOrTooLong_IsRejected()
    {
        Assert.Equal(["Mevcut şifre zorunludur."], Errors(new("", "yeni-sifre-456"), "CurrentPassword"));
        Assert.Equal(["Şifre en çok 128 karakter olabilir."], Errors(new(new string('a', 129), "yeni-sifre-456"), "CurrentPassword"));
    }

    [Fact]
    public void NewPassword_LengthBoundaries()
    {
        Assert.Equal(["Yeni şifre zorunludur."], Errors(new("eski-sifre-123", ""), "NewPassword"));
        Assert.Equal(["Şifre en az 12 karakter olmalıdır."], Errors(new("eski-sifre-123", "12345678901"), "NewPassword"));
        Assert.Empty(Errors(new("eski-sifre-123", new string('b', 12)), "NewPassword"));
        Assert.Empty(Errors(new("eski-sifre-123", new string('b', 128)), "NewPassword"));
        Assert.Equal(["Şifre en çok 128 karakter olabilir."], Errors(new("eski-sifre-123", new string('b', 129)), "NewPassword"));
    }

    [Fact]
    public void NewPassword_SameAsCurrent_IsRejected()
    {
        var request = new ChangePasswordRequest("ayni-sifre-123", "ayni-sifre-123");

        Assert.Equal(["Yeni şifre mevcut şifreyle aynı olamaz."], Errors(request, "NewPassword"));
    }
}
