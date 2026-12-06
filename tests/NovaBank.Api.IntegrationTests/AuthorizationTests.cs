using System.Net;
using NovaBank.Api.IntegrationTests.Fixtures;

namespace NovaBank.Api.IntegrationTests;

// Kim neye erişebilir (spec §5.5). Müşteri başkasının kaydını 404 olarak görür ve hiçbir şeyi değiştiremez.
public sealed class AuthorizationTests(DatabaseApiFixture api) : IClassFixture<DatabaseApiFixture>
{
    private sealed record Party(HttpClient Client, Guid CustomerId, Guid AccountId, string Iban);

    private static string NewKey() => Guid.NewGuid().ToString();

    // Kayıt olur, bir hesap açar; personel hesaba para yatırır.
    private async Task<Party> CustomerWithAccountAsync(decimal balance = 100m)
    {
        var (client, customerId, _) = await api.RegisterCustomerAsync();
        var account = await (await client.PostJsonAsync(
            $"/api/customers/{customerId}/accounts", """{"currency":"TRY"}""")).ReadDataAsync();
        var accountId = account.GetProperty("id").GetGuid();

        if (balance > 0)
        {
            var deposit = await api.Client.PostJsonAsync(
                $"/api/accounts/{accountId}/deposit", $$"""{"amount":{{balance}}}""", NewKey());
            Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
        }

        return new Party(client, customerId, accountId, account.GetProperty("iban").GetString()!);
    }

    private async Task<decimal> BalanceAsync(Guid accountId) =>
        (await (await api.Client.GetAsync($"/api/accounts/{accountId}")).ReadDataAsync()).GetProperty("balance").GetDecimal();

    private static IEnumerable<Func<HttpClient, Task<HttpResponseMessage>>> AllEndpoints(Party target) =>
    [
        c => c.GetAsync("/api/customers"),
        c => c.PostJsonAsync("/api/customers", """{"firstName":"A","lastName":"B","email":"x@example.com"}"""),
        c => c.GetAsync($"/api/customers/{target.CustomerId}"),
        c => c.GetAsync($"/api/customers/{target.CustomerId}/accounts"),
        c => c.PostJsonAsync($"/api/customers/{target.CustomerId}/accounts", """{"currency":"TRY"}"""),
        c => c.GetAsync($"/api/accounts/{target.AccountId}"),
        c => c.GetAsync($"/api/accounts/{target.AccountId}/transactions"),
        c => c.PostAsync($"/api/accounts/{target.AccountId}/close", content: null),
        c => c.PostJsonAsync($"/api/accounts/{target.AccountId}/deposit", """{"amount":1}""", NewKey()),
        c => c.PostJsonAsync($"/api/accounts/{target.AccountId}/withdraw", """{"amount":1}""", NewKey()),
        c => c.PostJsonAsync($"/api/accounts/{target.AccountId}/transfers",
            $$"""{"toIban":"{{target.Iban}}","amount":1}""", NewKey()),
    ];

    [Fact]
    public async Task Anonymous_GetsUnauthorizedEverywhere()
    {
        var target = await CustomerWithAccountAsync();
        var anonymous = api.CreateAnonymousClient();

        foreach (var call in AllEndpoints(target))
        {
            await (await call(anonymous)).AssertProblemAsync(401, "7236");
        }

        Assert.Equal(100m, await BalanceAsync(target.AccountId));
    }

    [Fact]
    public async Task Customer_StaffOnlyEndpoints_Return403()
    {
        var me = await CustomerWithAccountAsync();

        await (await me.Client.GetAsync("/api/customers")).AssertProblemAsync(403, "7237");
        await (await me.Client.PostJsonAsync("/api/customers",
            """{"firstName":"A","lastName":"B","email":"y@example.com"}""")).AssertProblemAsync(403, "7237");
        var deposit = await me.Client.PostJsonAsync($"/api/accounts/{me.AccountId}/deposit", """{"amount":1}""", NewKey());
        await deposit.AssertProblemAsync(403, "7237");
        Assert.Equal("Bu işlem için yetkiniz yok.", (await deposit.ReadJsonAsync()).GetProperty("title").GetString());

        Assert.Equal(100m, await BalanceAsync(me.AccountId));
    }

    [Fact]
    public async Task Customer_CanUseOwnData()
    {
        var me = await CustomerWithAccountAsync();
        var other = await CustomerWithAccountAsync(0m);
        var c = me.Client;

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/customers/{me.CustomerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/customers/{me.CustomerId}/accounts")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/accounts/{me.AccountId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync($"/api/accounts/{me.AccountId}/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PostJsonAsync(
            $"/api/accounts/{me.AccountId}/withdraw", """{"amount":10}""", NewKey())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PostJsonAsync($"/api/accounts/{me.AccountId}/transfers",
            $$"""{"toIban":"{{other.Iban}}","amount":20}""", NewKey())).StatusCode);

        var second = await (await c.PostJsonAsync(
            $"/api/customers/{me.CustomerId}/accounts", """{"currency":"USD"}""")).ReadDataAsync();
        Assert.Equal(HttpStatusCode.OK,
            (await c.PostAsync($"/api/accounts/{second.GetProperty("id").GetGuid()}/close", content: null)).StatusCode);

        Assert.Equal(70m, await BalanceAsync(me.AccountId));
        Assert.Equal(20m, await BalanceAsync(other.AccountId));
    }

    [Fact]
    public async Task Customer_OtherCustomersData_LooksNotFoundAndStaysUnchanged()
    {
        var me = await CustomerWithAccountAsync();
        var other = await CustomerWithAccountAsync();
        var c = me.Client;

        await (await c.GetAsync($"/api/customers/{other.CustomerId}")).AssertProblemAsync(404, "7232");
        await (await c.GetAsync($"/api/customers/{other.CustomerId}/accounts")).AssertProblemAsync(404, "7232");
        await (await c.PostJsonAsync($"/api/customers/{other.CustomerId}/accounts", """{"currency":"TRY"}"""))
            .AssertProblemAsync(404, "7232");
        await (await c.GetAsync($"/api/accounts/{other.AccountId}")).AssertProblemAsync(404, "7557");
        await (await c.GetAsync($"/api/accounts/{other.AccountId}/transactions")).AssertProblemAsync(404, "7557");
        await (await c.PostAsync($"/api/accounts/{other.AccountId}/close", content: null)).AssertProblemAsync(404, "7557");
        await (await c.PostJsonAsync($"/api/accounts/{other.AccountId}/withdraw", """{"amount":1}""", NewKey()))
            .AssertProblemAsync(404, "7557");
        await (await c.PostJsonAsync($"/api/accounts/{other.AccountId}/transfers",
            $$"""{"toIban":"{{me.Iban}}","amount":1}""", NewKey())).AssertProblemAsync(404, "7557");

        Assert.Equal(100m, await BalanceAsync(other.AccountId));
        Assert.Equal(100m, await BalanceAsync(me.AccountId));
        var accounts = await (await api.Client.GetAsync($"/api/customers/{other.CustomerId}/accounts")).ReadDataAsync();
        Assert.Equal(1, accounts.GetArrayLength());
        Assert.Equal("Open", accounts[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Customer_OtherAccountWithZeroBalance_CannotBeClosed()
    {
        var me = await CustomerWithAccountAsync();
        var other = await CustomerWithAccountAsync(0m);

        await (await me.Client.PostAsync($"/api/accounts/{other.AccountId}/close", content: null))
            .AssertProblemAsync(404, "7557");

        var account = await (await api.Client.GetAsync($"/api/accounts/{other.AccountId}")).ReadDataAsync();
        Assert.Equal("Open", account.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Staff_CanUseEveryEndpoint()
    {
        var target = await CustomerWithAccountAsync();
        var staff = api.Client;

        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/api/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync($"/api/customers/{target.CustomerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync($"/api/accounts/{target.AccountId}/transactions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostJsonAsync(
            $"/api/accounts/{target.AccountId}/withdraw", """{"amount":1}""", NewKey())).StatusCode);
        var other = await CustomerWithAccountAsync(0m);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostJsonAsync($"/api/accounts/{target.AccountId}/transfers",
            $$"""{"toIban":"{{other.Iban}}","amount":1}""", NewKey())).StatusCode);

        Assert.Equal(98m, await BalanceAsync(target.AccountId));
    }

    [Fact]
    public async Task IdempotencyKeys_AreScopedPerUser()
    {
        var first = await CustomerWithAccountAsync();
        var second = await CustomerWithAccountAsync();
        var key = NewKey();

        var a = await first.Client.PostJsonAsync($"/api/accounts/{first.AccountId}/withdraw", """{"amount":5}""", key);
        var b = await second.Client.PostJsonAsync($"/api/accounts/{second.AccountId}/withdraw", """{"amount":7}""", key);
        var staff = await api.Client.PostJsonAsync($"/api/accounts/{first.AccountId}/deposit", """{"amount":3}""", key);

        Assert.Equal(HttpStatusCode.OK, a.StatusCode);
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        Assert.Equal(HttpStatusCode.OK, staff.StatusCode);
        Assert.False(b.Headers.Contains("Idempotent-Replayed"));
        Assert.False(staff.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal(98m, await BalanceAsync(first.AccountId));
        Assert.Equal(93m, await BalanceAsync(second.AccountId));
    }
}
