using System.Text.RegularExpressions;

namespace NovaBank.E2E.Tests;

public sealed class AuthTests(AppFixture app) : PageTest(app)
{
    protected override bool SignInAsStaff => false;

    private ILocator Field(string label) => Page.GetByLabel(label, new() { Exact = true });

    private async Task LoginAsync(string email, string password)
    {
        await Field("E-posta").FillAsync(email);
        await Field("Şifre").FillAsync(password);
        await Button("Giriş yap").ClickAsync();
    }

    [Fact]
    public async Task Anonymous_IsSentToLogin()
    {
        await Page.GotoAsync("/");

        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Giriş yap" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Register_OpensOwnPageWithoutStaffFeatures()
    {
        await Page.GotoAsync("/giris");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Kayıt ol" }).ClickAsync();
        await Field("Ad").FillAsync("Ayşe");
        await Field("Soyad").FillAsync("Yılmaz");
        await Field("E-posta").FillAsync($"{Guid.NewGuid():N}@example.com");
        await Field("Şifre").FillAsync(AppFixture.CustomerPassword);
        await Button("Kayıt ol").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/customers/[0-9a-f-]{36}"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Ayşe Yılmaz", Level = 1 })).ToBeVisibleAsync();
        await Expect(Page.GetByText("Müşteri", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Müşteriler" })).ToHaveCountAsync(0);

        await Button("Hesap aç").First.ClickAsync();
        await Dialog.GetByText("TRY", new() { Exact = false }).First.ClickAsync();
        await DialogButton("Hesap aç").ClickAsync();
        await Expect(Page.GetByTestId("balance")).ToHaveTextAsync("0,00 TL");
        await Expect(Button("Para yatır")).ToHaveCountAsync(0);
        await Expect(Button("Para çek")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Register_ShortPassword_ShowsFieldError()
    {
        await Page.GotoAsync("/kayit");
        await Field("Ad").FillAsync("Ayşe");
        await Field("Soyad").FillAsync("Yılmaz");
        await Field("E-posta").FillAsync($"{Guid.NewGuid():N}@example.com");
        await Field("Şifre").FillAsync("kisa");
        await Button("Kayıt ol").ClickAsync();

        await Expect(Page.GetByText("Şifre en az 12 karakter olmalıdır.")).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/kayit"));
    }

    [Fact]
    public async Task Customer_OtherCustomersPage_IsNotFound()
    {
        var other = await App.CreateCustomerAsync();
        await App.RegisterAsync(Context);

        await Page.GotoAsync($"/customers/{other}");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Müşteri bulunamadı." })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Customer_HomeGoesToOwnPage()
    {
        var me = await App.RegisterAsync(Context);

        await Page.GotoAsync("/");

        await Expect(Page).ToHaveURLAsync(new Regex($"/customers/{me}"));
    }

    [Fact]
    public async Task Login_WrongPassword_ShowsMessage()
    {
        await Page.GotoAsync("/giris");

        await LoginAsync(AppFixture.StaffEmail, "yanlis-sifre-123");

        await Expect(Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("E-posta veya şifre hatalı.");
        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
    }

    [Fact]
    public async Task Login_PasswordCanBeShown()
    {
        await Page.GotoAsync("/giris");
        await Field("Şifre").FillAsync("gizli-sifre");

        await Button("Şifreyi göster").ClickAsync();

        await Expect(Field("Şifre")).ToHaveAttributeAsync("type", "text");
        await Button("Şifreyi gizle").ClickAsync();
        await Expect(Field("Şifre")).ToHaveAttributeAsync("type", "password");
    }

    [Fact]
    public async Task Login_ReturnsToRequestedPage()
    {
        var customer = await App.CreateCustomerAsync("Can", "Demir");

        await Page.GotoAsync($"/customers/{customer}");
        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
        await LoginAsync(AppFixture.StaffEmail, AppFixture.StaffPassword);

        await Expect(Page).ToHaveURLAsync(new Regex($"/customers/{customer}"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Can Demir", Level = 1 })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData("//evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("/\t/evil.example")]
    [InlineData("/\n/evil.example")]
    public async Task Login_IgnoresExternalNext(string next)
    {
        await Page.GotoAsync($"/giris?next={Uri.EscapeDataString(next)}");

        await LoginAsync(AppFixture.StaffEmail, AppFixture.StaffPassword);

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Müşteriler", Level = 1 })).ToBeVisibleAsync();
        Assert.StartsWith(App.BaseUrl, Page.Url);
    }

    [Fact]
    public async Task Staff_SeesBadgeAndCanLogOut()
    {
        await Page.GotoAsync("/giris");
        await LoginAsync(AppFixture.StaffEmail, AppFixture.StaffPassword);
        await Expect(Page.GetByText("Personel", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(Page.GetByText(AppFixture.StaffEmail)).ToBeVisibleAsync();

        await Button("Çıkış yap").ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
        await Page.GotoAsync("/");
        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
    }

    [Fact]
    public async Task SessionExpired_SendsToLoginWithMessage()
    {
        await App.SignInAsync(Context, AppFixture.StaffEmail, AppFixture.StaffPassword);
        await Page.GotoAsync("/");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Müşteriler", Level = 1 })).ToBeVisibleAsync();

        await Context.ClearCookiesAsync();
        await Button("Müşteri ekle").ClickAsync();
        await Dialog.GetByLabel("Ad", new() { Exact = true }).FillAsync("Can");
        await Dialog.GetByLabel("Soyad", new() { Exact = true }).FillAsync("Demir");
        await Dialog.GetByLabel("E-posta", new() { Exact = true }).FillAsync($"{Guid.NewGuid():N}@example.com");
        await Dialog.Locator("form").EvaluateAsync("form => form.requestSubmit()");

        await Expect(Page).ToHaveURLAsync(new Regex("/giris"));
        await Expect(Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Oturumun sona erdi, tekrar giriş yap.");
    }
}
