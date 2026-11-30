using System.Net;
using System.Text.Json;
using NovaBank.Api.IntegrationTests.Fixtures;

namespace NovaBank.Api.IntegrationTests;

public sealed class TransferTests(DatabaseApiFixture api) : IClassFixture<DatabaseApiFixture>
{
    private sealed record TestAccount(Guid Id, string Iban);

    private async Task<TestAccount> OpenAccountAsync(string? balance = null, string currency = "TRY")
    {
        var customer = await api.Client.PostJsonAsync("/api/customers",
            $$"""{"firstName":"Eren","lastName":"Utku","email":"{{Guid.NewGuid():N}}@example.com"}""");
        var customerId = (await customer.ReadDataAsync()).GetProperty("id").GetGuid();
        var account = await (await api.Client.PostJsonAsync(
            $"/api/customers/{customerId}/accounts", $$"""{"currency":"{{currency}}"}""")).ReadDataAsync();
        var result = new TestAccount(account.GetProperty("id").GetGuid(), account.GetProperty("iban").GetString()!);

        if (balance is not null)
        {
            var deposit = await api.Client.PostJsonAsync(
                $"/api/accounts/{result.Id}/deposit", $$"""{"amount":{{balance}}}""", NewKey());
            Assert.Equal(HttpStatusCode.OK, deposit.StatusCode);
        }

        return result;
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private Task<HttpResponseMessage> TransferAsync(
        Guid fromId, string? toIban, string amount, string? description = null, string? key = null) =>
        api.Client.PostJsonAsync(
            $"/api/accounts/{fromId}/transfers",
            JsonSerializer.Serialize(new { toIban, amount = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), description }),
            key ?? NewKey());

    private async Task<decimal> GetBalanceAsync(Guid id) =>
        (await (await api.Client.GetAsync($"/api/accounts/{id}")).ReadDataAsync()).GetProperty("balance").GetDecimal();

    private async Task<JsonElement[]> ItemsAsync(Guid id) =>
        (await (await api.Client.GetAsync($"/api/accounts/{id}/transactions?pageSize=100")).ReadDataAsync())
        .GetProperty("items").EnumerateArray().ToArray();

    private static bool IsReplayed(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.Single() == "true";

    // Hareketleri eskiden yeniye yürüyüp her adımda bakiyeyi doğrular.
    private async Task AssertLedgerMatchesBalanceAsync(Guid id)
    {
        var running = 0m;
        foreach (var item in (await ItemsAsync(id)).Reverse())
        {
            var amount = item.GetProperty("amount").GetDecimal();
            running += item.GetProperty("type").GetString() is "Deposit" or "TransferIn" ? amount : -amount;
            Assert.Equal(running, item.GetProperty("balanceAfter").GetDecimal());
        }

        Assert.Equal(running, await GetBalanceAsync(id));
    }

    [Fact]
    public async Task Transfer_MovesMoneyAndRecordsBothSides()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync("5");
        var spacedIban = string.Join(' ', to.Iban.Chunk(4).Select(x => new string(x)));

        var response = await TransferAsync(from.Id, spacedIban, "30.50", " Kira ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(IsReplayed(response));
        Assert.Equal("Havale yapıldı.", (await response.ReadJsonAsync()).GetProperty("message").GetString());
        var data = await response.ReadDataAsync();
        Assert.Equal(from.Id, data.GetProperty("accountId").GetGuid());
        Assert.Equal("TransferOut", data.GetProperty("type").GetString());
        Assert.Equal(30.50m, data.GetProperty("amount").GetDecimal());
        Assert.Equal(69.50m, data.GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(to.Iban, data.GetProperty("counterpartyIban").GetString());
        Assert.Equal("Kira", data.GetProperty("description").GetString());
        var transferId = data.GetProperty("transferId").GetGuid();

        Assert.Equal(69.50m, await GetBalanceAsync(from.Id));
        Assert.Equal(35.50m, await GetBalanceAsync(to.Id));

        var outgoing = (await ItemsAsync(from.Id))[0];
        Assert.Equal(data.GetProperty("id").GetGuid(), outgoing.GetProperty("id").GetGuid());
        Assert.Equal(transferId, outgoing.GetProperty("transferId").GetGuid());

        var incoming = (await ItemsAsync(to.Id))[0];
        Assert.Equal("TransferIn", incoming.GetProperty("type").GetString());
        Assert.Equal(30.50m, incoming.GetProperty("amount").GetDecimal());
        Assert.Equal(35.50m, incoming.GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(from.Iban, incoming.GetProperty("counterpartyIban").GetString());
        Assert.Equal("Kira", incoming.GetProperty("description").GetString());
        Assert.Equal(transferId, incoming.GetProperty("transferId").GetGuid());

        await AssertLedgerMatchesBalanceAsync(from.Id);
        await AssertLedgerMatchesBalanceAsync(to.Id);
    }

    [Fact]
    public async Task Deposit_HasNullTransferFields()
    {
        var account = await OpenAccountAsync("1");

        var item = (await ItemsAsync(account.Id))[0];

        Assert.Equal(JsonValueKind.Null, item.GetProperty("transferId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("counterpartyIban").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("description").ValueKind);
    }

    // Her ret durumunda iki hesabın bakiyesi ve hareketleri değişmemeli.
    private async Task AssertRejectedAsync(
        HttpResponseMessage response, int status, string code, string title, TestAccount from, decimal fromBalance,
        TestAccount? to = null, decimal toBalance = 0m)
    {
        await response.AssertProblemAsync(status, code);
        Assert.Equal(title, (await response.ReadJsonAsync()).GetProperty("title").GetString());
        Assert.Equal(fromBalance, await GetBalanceAsync(from.Id));
        Assert.DoesNotContain(await ItemsAsync(from.Id), x => x.GetProperty("type").GetString() == "TransferOut");

        if (to is not null)
        {
            Assert.Equal(toBalance, await GetBalanceAsync(to.Id));
            Assert.DoesNotContain(await ItemsAsync(to.Id), x => x.GetProperty("type").GetString() == "TransferIn");
        }
    }

    [Fact]
    public async Task Transfer_FromUnknownAccount_Returns404()
    {
        var to = await OpenAccountAsync();

        var response = await TransferAsync(Guid.NewGuid(), to.Iban, "1");

        await response.AssertProblemAsync(404, "7557");
        Assert.Equal(0m, await GetBalanceAsync(to.Id));
    }

    [Fact]
    public async Task Transfer_ToUnknownIban_Returns404()
    {
        var from = await OpenAccountAsync("100");

        var response = await TransferAsync(from.Id, UnusedIban(), "1");

        await AssertRejectedAsync(response, 404, "7560", "Alıcı hesap bulunamadı.", from, 100m);
    }

    // Geçerli biçimde ama hiçbir hesaba ait olmayan IBAN (16 haneli rastgele numarada çakışma olasılığı ihmal edilebilir).
    private static string UnusedIban() => NovaBank.Domain.Accounts.Iban.Generate().Value;

    [Fact]
    public async Task Transfer_ToSameAccount_Returns400()
    {
        var from = await OpenAccountAsync("100");

        var response = await TransferAsync(from.Id, from.Iban, "1");

        await AssertRejectedAsync(response, 400, "7561", "Aynı hesaba havale yapılamaz.", from, 100m);
    }

    [Fact]
    public async Task Transfer_FromClosedAccount_Returns409()
    {
        var from = await OpenAccountAsync();
        await api.Client.PostAsync($"/api/accounts/{from.Id}/close", content: null);
        var to = await OpenAccountAsync();

        var response = await TransferAsync(from.Id, to.Iban, "1");

        await AssertRejectedAsync(response, 409, "7556", "Hesap kapalı.", from, 0m, to, 0m);
    }

    [Fact]
    public async Task Transfer_ToClosedAccount_Returns409()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync();
        await api.Client.PostAsync($"/api/accounts/{to.Id}/close", content: null);

        var response = await TransferAsync(from.Id, to.Iban, "1");

        await AssertRejectedAsync(response, 409, "7556", "Alıcı hesap kapalı.", from, 100m, to, 0m);
    }

    [Fact]
    public async Task Transfer_DifferentCurrency_Returns409()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync(currency: "USD");

        var response = await TransferAsync(from.Id, to.Iban, "1");

        await AssertRejectedAsync(response, 409, "7562", "Hesapların para birimi farklı.", from, 100m, to, 0m);
    }

    [Fact]
    public async Task Transfer_MoreThanBalance_Returns409()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync();

        var response = await TransferAsync(from.Id, to.Iban, "100.01");

        await AssertRejectedAsync(response, 409, "7555", "Bakiye yetersiz.", from, 100m, to, 0m);
    }

    [Fact]
    public async Task Transfer_PastReceiverMaxBalance_Returns409()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync();
        await api.ExecuteAsync(context => Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions
            .ExecuteSqlRawAsync(context.Database, "UPDATE accounts SET balance = 999999999999.99 WHERE id = {0}", to.Id));

        var response = await TransferAsync(from.Id, to.Iban, "0.01");

        await AssertRejectedAsync(response, 409, "7559", "Alıcı hesap bakiyesi üst sınırı aşılır.",
            from, 100m, to, 999_999_999_999.99m);
    }

    [Fact]
    public async Task Transfer_InvalidBody_Returns400WithFieldErrors()
    {
        var from = await OpenAccountAsync("100");

        var response = await api.Client.PostJsonAsync($"/api/accounts/{from.Id}/transfers",
            $$"""{"toIban":"TR00","amount":0,"description":"{{new string('a', 141)}}"}""", NewKey());

        await response.AssertProblemAsync(400, "7000");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal("Geçerli bir IBAN girin.", errors.GetProperty("toIban")[0].GetString());
        Assert.Equal("Tutar 0'dan büyük, en çok 1.000.000 ve en çok 2 ondalıklı olmalıdır.",
            errors.GetProperty("amount")[0].GetString());
        Assert.Equal("Açıklama en çok 140 karakter olabilir.", errors.GetProperty("description")[0].GetString());
        Assert.Equal(100m, await GetBalanceAsync(from.Id));
    }

    [Fact]
    public async Task Transfer_WithoutKey_Returns400()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync();

        var response = await api.Client.PostJsonAsync($"/api/accounts/{from.Id}/transfers",
            $$"""{"toIban":"{{to.Iban}}","amount":1}""", idempotencyKey: null);

        await response.AssertProblemAsync(400, "7000");
        Assert.Equal(100m, await GetBalanceAsync(from.Id));
    }

    [Fact]
    public async Task Transfer_SameKeyTwice_MovesOnce()
    {
        var from = await OpenAccountAsync("100");
        var to = await OpenAccountAsync();
        var key = NewKey();

        var first = await TransferAsync(from.Id, to.Iban, "10", "Kira", key);
        var second = await TransferAsync(from.Id, to.Iban.ToLowerInvariant(), "10.00", "Kira ", key);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True(IsReplayed(second));
        Assert.Equal((await first.ReadDataAsync()).GetProperty("id").GetGuid(),
            (await second.ReadDataAsync()).GetProperty("id").GetGuid());
        Assert.Equal(90m, await GetBalanceAsync(from.Id));
        Assert.Equal(10m, await GetBalanceAsync(to.Id));

        await (await TransferAsync(from.Id, to.Iban, "10", "Başka", key)).AssertProblemAsync(422, "7563");
        Assert.Equal(90m, await GetBalanceAsync(from.Id));
    }

    [Fact]
    public async Task Transfer_Concurrently_NeverOverdraws()
    {
        var from = await OpenAccountAsync("75");
        var to = await OpenAccountAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => TransferAsync(from.Id, to.Iban, "10")));

        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            await response.AssertProblemAsync(409, "7555");
        }

        Assert.Equal(5m, await GetBalanceAsync(from.Id));
        Assert.Equal(70m, await GetBalanceAsync(to.Id));
        await AssertLedgerMatchesBalanceAsync(from.Id);
        await AssertLedgerMatchesBalanceAsync(to.Id);
    }

    [Fact]
    public async Task Transfer_OppositeDirectionsConcurrently_NoDeadlockAndTotalKept()
    {
        var a = await OpenAccountAsync("1000");
        var b = await OpenAccountAsync("1000");

        var requests = Enumerable.Range(0, 40).Select(i => i % 2 == 0
            ? TransferAsync(a.Id, b.Iban, "10")
            : TransferAsync(b.Id, a.Iban, "10"));
        var responses = await Task.WhenAll(requests);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1000m, await GetBalanceAsync(a.Id));
        Assert.Equal(1000m, await GetBalanceAsync(b.Id));
        await AssertLedgerMatchesBalanceAsync(a.Id);
        await AssertLedgerMatchesBalanceAsync(b.Id);
    }
}
