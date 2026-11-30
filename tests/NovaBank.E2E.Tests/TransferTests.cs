using NovaBank.Domain.Accounts;

namespace NovaBank.E2E.Tests;

public sealed class TransferTests(AppFixture app) : PageTest(app)
{
    private ILocator Balance => Page.GetByTestId("balance");
    private ILocator Rows => Page.GetByTestId("transaction");
    private ILocator IbanInput => Dialog.GetByLabel("Alıcı IBAN");
    private ILocator AmountInput => Dialog.GetByLabel("Tutar");
    private ILocator DescriptionInput => Dialog.GetByLabel("Açıklama (isteğe bağlı)");

    private static string Spaced(string iban) => string.Join(' ', iban.Chunk(4).Select(x => new string(x)));

    private async Task<(Guid CustomerId, Guid AccountId)> OpenPageAsync(decimal balance)
    {
        var customerId = await App.CreateCustomerAsync();
        var accountId = await App.OpenAccountAsync(customerId, balance: balance);
        await Page.GotoAsync($"/customers/{customerId}");
        await Expect(Balance).ToBeVisibleAsync();
        return (customerId, accountId);
    }

    private async Task FillAsync(string iban, string amount, string? description = null)
    {
        await Button("Havale").ClickAsync();
        await IbanInput.FillAsync(iban);
        await AmountInput.FillAsync(amount);
        if (description is not null)
        {
            await DescriptionInput.FillAsync(description);
        }
    }

    [Fact]
    public async Task Transfer_BetweenCustomers_ShowsOnBothSides()
    {
        var receiverCustomer = await App.CreateCustomerAsync("Ayşe", "Yılmaz");
        var receiver = await App.OpenAccountAsync(receiverCustomer);
        var receiverIban = await App.GetIbanAsync(receiver);
        var (_, sender) = await OpenPageAsync(100);
        var senderIban = await App.GetIbanAsync(sender);

        await FillAsync(Spaced(receiverIban).ToLowerInvariant(), "30,5", "Kira");
        await Expect(Dialog.GetByText("4/140")).ToBeVisibleAsync();
        await DialogButton("Havale yap").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("Havale yapıldı.");
        await Expect(Dialog).ToHaveCountAsync(0);
        await Expect(Balance).ToHaveTextAsync("69,50 TL");
        await Expect(Rows.Nth(0)).ToContainTextAsync("Giden havale");
        await Expect(Rows.Nth(0)).ToContainTextAsync("−30,50 TL");
        await Expect(Rows.Nth(0)).ToContainTextAsync(Spaced(receiverIban));
        await Expect(Rows.Nth(0)).ToContainTextAsync("Kira");

        await Page.GotoAsync($"/customers/{receiverCustomer}");
        await Expect(Balance).ToHaveTextAsync("30,50 TL");
        await Expect(Rows).ToHaveCountAsync(1);
        await Expect(Rows.Nth(0)).ToContainTextAsync("Gelen havale");
        await Expect(Rows.Nth(0)).ToContainTextAsync("+30,50 TL");
        await Expect(Rows.Nth(0)).ToContainTextAsync(Spaced(senderIban));
        await Expect(Rows.Nth(0)).ToContainTextAsync("Kira");
    }

    [Fact]
    public async Task Transfer_InsufficientBalance_ShowsMessage()
    {
        var receiver = await App.OpenAccountAsync(await App.CreateCustomerAsync());
        var (_, sender) = await OpenPageAsync(10);

        await FillAsync(await App.GetIbanAsync(receiver), "20");
        await DialogButton("Havale yap").ClickAsync();

        await Expect(Dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Bakiye yetersiz.");
        Assert.Equal(10m, await App.GetBalanceAsync(sender));
    }

    [Fact]
    public async Task Transfer_UnknownIban_ShowsMessage()
    {
        await OpenPageAsync(10);

        await FillAsync(Iban.Generate().Value, "1");
        await DialogButton("Havale yap").ClickAsync();

        await Expect(Dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Alıcı hesap bulunamadı.");
    }

    [Theory]
    [InlineData("TR00", "IBAN TR ile başlayan 26 karakter olmalı.")]
    [InlineData("", "IBAN TR ile başlayan 26 karakter olmalı.")]
    public async Task Transfer_BadIbanFormat_ShowsFieldErrorWithoutSending(string iban, string message)
    {
        var (_, sender) = await OpenPageAsync(10);
        var sent = false;
        Page.Request += (_, request) => sent |= request.Url.Contains("/transfers");

        await FillAsync(iban, "1");
        await DialogButton("Havale yap").ClickAsync();

        await Expect(Dialog.GetByText(message)).ToBeVisibleAsync();
        Assert.False(sent);
        Assert.Equal(10m, await App.GetBalanceAsync(sender));
    }

    [Fact]
    public async Task Transfer_WrongCheckDigits_ShowsServerFieldError()
    {
        var receiverIban = await App.GetIbanAsync(await App.OpenAccountAsync(await App.CreateCustomerAsync()));
        var wrong = $"TR{(int.Parse(receiverIban[2..4]) + 1) % 100:00}{receiverIban[4..]}";
        await OpenPageAsync(10);

        await FillAsync(wrong, "1");
        await DialogButton("Havale yap").ClickAsync();

        await Expect(Dialog.GetByText("Geçerli bir IBAN girin.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Transfer_ButtonDisabledWhenBalanceZero()
    {
        await OpenPageAsync(0);

        await Expect(Button("Havale")).ToBeDisabledAsync();
    }

    // Cevap kayboldu: "Tekrar dene" aynı anahtarla gönderir, para ikinci kez gitmez.
    [Fact]
    public async Task Transfer_WhenResponseIsLost_RetryDoesNotDuplicate()
    {
        var receiver = await App.OpenAccountAsync(await App.CreateCustomerAsync());
        var (_, sender) = await OpenPageAsync(100);
        var calls = 0;
        await Page.RouteAsync("**/transfers", async route =>
        {
            if (++calls == 1)
            {
                await route.FetchAsync(); // Sunucu işler ama cevap tarayıcıya ulaşmaz.
                await route.AbortAsync();
                return;
            }

            await route.ContinueAsync();
        });

        await FillAsync(await App.GetIbanAsync(receiver), "10");
        await DialogButton("Havale yap").ClickAsync();
        await Expect(Dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Sonuç belirsiz");
        await DialogButton("Tekrar dene").ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("Havale yapıldı.");
        await Expect(Balance).ToHaveTextAsync("90,00 TL");
        Assert.Equal(90m, await App.GetBalanceAsync(sender));
        Assert.Equal(10m, await App.GetBalanceAsync(receiver));
    }
}
