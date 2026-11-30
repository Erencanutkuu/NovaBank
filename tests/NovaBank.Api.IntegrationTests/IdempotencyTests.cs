using System.Net;
using NovaBank.Api.IntegrationTests.Fixtures;

namespace NovaBank.Api.IntegrationTests;

public sealed class IdempotencyTests(DatabaseApiFixture api) : IClassFixture<DatabaseApiFixture>
{
    private const string ReplayedHeader = "Idempotent-Replayed";

    private async Task<Guid> OpenAccountAsync(string? balance = null)
    {
        var customer = await api.Client.PostJsonAsync("/api/customers",
            $$"""{"firstName":"Eren","lastName":"Utku","email":"{{Guid.NewGuid():N}}@example.com"}""");
        var customerId = (await customer.ReadDataAsync()).GetProperty("id").GetGuid();
        var account = await api.Client.PostJsonAsync($"/api/customers/{customerId}/accounts", """{"currency":"TRY"}""");
        var id = (await account.ReadDataAsync()).GetProperty("id").GetGuid();

        if (balance is not null)
        {
            Assert.Equal(HttpStatusCode.OK, (await DepositAsync(id, balance, NewKey())).StatusCode);
        }

        return id;
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private Task<HttpResponseMessage> DepositAsync(Guid id, string amount, string? key) =>
        api.Client.PostJsonAsync($"/api/accounts/{id}/deposit", $$"""{"amount":{{amount}}}""", key);

    private Task<HttpResponseMessage> WithdrawAsync(Guid id, string amount, string? key) =>
        api.Client.PostJsonAsync($"/api/accounts/{id}/withdraw", $$"""{"amount":{{amount}}}""", key);

    private async Task<decimal> GetBalanceAsync(Guid id) =>
        (await (await api.Client.GetAsync($"/api/accounts/{id}")).ReadDataAsync()).GetProperty("balance").GetDecimal();

    private async Task<int> CountAsync(Guid id) =>
        (await (await api.Client.GetAsync($"/api/accounts/{id}/transactions")).ReadDataAsync())
        .GetProperty("totalCount").GetInt32();

    private static bool IsReplayed(HttpResponseMessage response) =>
        response.Headers.TryGetValues(ReplayedHeader, out var values) && values.Single() == "true";

    [Theory]
    [InlineData(null, "Idempotency-Key başlığı zorunludur.")]
    [InlineData("", "Idempotency-Key başlığı zorunludur.")]
    [InlineData("   ", "Idempotency-Key başlığı zorunludur.")]
    [InlineData("a b", "Idempotency-Key en çok 100 karakter olmalı ve yalnızca harf, rakam ve işaret içermelidir.")]
    [InlineData("anahtar-ğ", "Idempotency-Key en çok 100 karakter olmalı ve yalnızca harf, rakam ve işaret içermelidir.")]
    public async Task MoneyMoves_WithMissingOrInvalidKey_Return400(string? key, string message)
    {
        var id = await OpenAccountAsync("100");

        foreach (var response in new[] { await DepositAsync(id, "1", key), await WithdrawAsync(id, "1", key) })
        {
            await response.AssertProblemAsync(400, "7000");
            Assert.Equal([message], (await response.ReadJsonAsync()).GetProperty("errors")
                .GetProperty("Idempotency-Key").EnumerateArray().Select(x => x.GetString()!));
        }

        Assert.Equal(100m, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task Deposit_KeyLengthBoundary()
    {
        var id = await OpenAccountAsync();

        Assert.Equal(HttpStatusCode.OK, (await DepositAsync(id, "1", new string('k', 100))).StatusCode);
        await (await DepositAsync(id, "1", new string('x', 101))).AssertProblemAsync(400, "7000");

        Assert.Equal(1m, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task Deposit_SameKeyTwice_MovesMoneyOnce()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        var first = await DepositAsync(id, "10", key);
        var second = await DepositAsync(id, "10", key);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(IsReplayed(first));
        Assert.True(IsReplayed(second));
        var firstData = await first.ReadDataAsync();
        var secondData = await second.ReadDataAsync();
        Assert.Equal(firstData.GetProperty("id").GetGuid(), secondData.GetProperty("id").GetGuid());
        Assert.Equal(firstData.GetProperty("balanceAfter").GetDecimal(), secondData.GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(firstData.GetProperty("createdAt").GetRawText(), secondData.GetProperty("createdAt").GetRawText());
        Assert.Equal("Para yatırıldı.", (await second.ReadJsonAsync()).GetProperty("message").GetString());
        Assert.Equal(10m, await GetBalanceAsync(id));
        Assert.Equal(1, await CountAsync(id));
    }

    [Fact]
    public async Task Deposit_SameKeyEquivalentAmount_Replays()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        await DepositAsync(id, "10", key);
        var second = await DepositAsync(id, "10.00", key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True(IsReplayed(second));
        Assert.Equal(10m, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task Deposit_SameKeyDifferentAmount_Returns422()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        await DepositAsync(id, "10", key);
        var second = await DepositAsync(id, "11", key);

        await second.AssertProblemAsync(422, "7563");
        Assert.Equal("Bu Idempotency-Key farklı bir istekte kullanılmış.",
            (await second.ReadJsonAsync()).GetProperty("title").GetString());
        Assert.Equal(10m, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task SameKeyOnDifferentOperationOrAccount_Returns422()
    {
        var id = await OpenAccountAsync("100");
        var other = await OpenAccountAsync();
        var key = NewKey();

        Assert.Equal(HttpStatusCode.OK, (await DepositAsync(id, "10", key)).StatusCode);

        await (await WithdrawAsync(id, "10", key)).AssertProblemAsync(422, "7563");
        await (await DepositAsync(other, "10", key)).AssertProblemAsync(422, "7563");
        Assert.Equal(110m, await GetBalanceAsync(id));
        Assert.Equal(0m, await GetBalanceAsync(other));
    }

    [Fact]
    public async Task Withdraw_FailedRequestKeyCanBeRetried()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        await (await WithdrawAsync(id, "50", key)).AssertProblemAsync(409, "7555");
        await DepositAsync(id, "100", NewKey());
        var retry = await WithdrawAsync(id, "50", key);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.False(IsReplayed(retry));
        Assert.Equal(50m, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task Deposit_InvalidBodyDoesNotConsumeKey()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        await (await DepositAsync(id, "0", key)).AssertProblemAsync(400, "7000");
        var retry = await DepositAsync(id, "5", key);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.False(IsReplayed(retry));
    }

    [Fact]
    public async Task Deposit_SameKeyConcurrently_MovesMoneyOnce()
    {
        var id = await OpenAccountAsync();
        var key = NewKey();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => DepositAsync(id, "10", key)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Single(responses, r => !IsReplayed(r));
        Assert.Equal(10m, await GetBalanceAsync(id));
        Assert.Equal(1, await CountAsync(id));
    }
}
