using System.Text;
using System.Text.Json;

namespace NovaBank.Api.IntegrationTests.Fixtures;

public static class JsonHttpExtensions
{
    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string path, string json) =>
        client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));

    // Para hareketi istekleri Idempotency-Key başlığı ister; null verilirse başlık eklenmez.
    public static Task<HttpResponseMessage> PostJsonAsync(
        this HttpClient client, string path, string json, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        if (idempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        return client.SendAsync(request);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    public static async Task<JsonElement> ReadDataAsync(this HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("data");

    public static async Task AssertProblemAsync(this HttpResponseMessage response, int status, string errorCode)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(errorCode, (await response.ReadJsonAsync()).GetProperty("errorCode").GetString());
    }
}
