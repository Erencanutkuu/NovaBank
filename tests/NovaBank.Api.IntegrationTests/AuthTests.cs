using System.Net;
using System.Text.Json;
using NovaBank.Api.IntegrationTests.Fixtures;

namespace NovaBank.Api.IntegrationTests;

public sealed class AuthTests(DatabaseApiFixture api) : IClassFixture<DatabaseApiFixture>
{
    private const string Password = DatabaseApiFixture.CustomerPassword;

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string password = Password) =>
        client.PostJsonAsync("/api/auth/register",
            JsonSerializer.Serialize(new { firstName = "Eren", lastName = "Utku", email, password }));

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostJsonAsync("/api/auth/login", JsonSerializer.Serialize(new { email, password }));

    private static async Task<(int Status, string Code, string Title)> ProblemAsync(HttpResponseMessage response)
    {
        var json = await response.ReadJsonAsync();
        return ((int)response.StatusCode, json.GetProperty("errorCode").GetString()!, json.GetProperty("title").GetString()!);
    }

    [Fact]
    public async Task Register_CreatesCustomerAndSignsIn()
    {
        var client = api.CreateAnonymousClient();
        var email = NewEmail();

        var response = await RegisterAsync(client, email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Kayıt tamamlandı.", (await response.ReadJsonAsync()).GetProperty("message").GetString());
        var data = await response.ReadDataAsync();
        Assert.Equal(email, data.GetProperty("email").GetString());
        Assert.Equal("Customer", data.GetProperty("role").GetString());
        Assert.Equal("Eren", data.GetProperty("firstName").GetString());
        Assert.Equal("Utku", data.GetProperty("lastName").GetString());
        var customerId = data.GetProperty("customerId").GetGuid();

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("novabank.session="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);

        var me = await (await client.GetAsync("/api/auth/me")).ReadDataAsync();
        Assert.Equal(data.GetProperty("id").GetGuid(), me.GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/customers/{customerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostJsonAsync(
            $"/api/customers/{customerId}/accounts", """{"currency":"TRY"}""")).StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409()
    {
        var email = NewEmail();
        await RegisterAsync(api.CreateAnonymousClient(), email);

        await (await RegisterAsync(api.CreateAnonymousClient(), email.ToUpperInvariant())).AssertProblemAsync(409, "7233");
        await (await RegisterAsync(api.CreateAnonymousClient(), DatabaseApiFixture.StaffEmail)).AssertProblemAsync(409, "7233");
    }

    [Fact]
    public async Task Register_EmailOfStaffCreatedCustomer_Returns409()
    {
        var email = NewEmail();
        await api.Client.PostJsonAsync("/api/customers",
            JsonSerializer.Serialize(new { firstName = "Eren", lastName = "Utku", email }));

        await (await RegisterAsync(api.CreateAnonymousClient(), email)).AssertProblemAsync(409, "7233");
    }

    [Fact]
    public async Task Register_ConcurrentSameEmail_CreatesOne()
    {
        var email = NewEmail();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RegisterAsync(api.CreateAnonymousClient(), email)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        foreach (var response in responses.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            await response.AssertProblemAsync(409, "7233");
        }
    }

    [Fact]
    public async Task Register_ShortPassword_Returns400()
    {
        var response = await RegisterAsync(api.CreateAnonymousClient(), NewEmail(), "kisa-sifre");

        await response.AssertProblemAsync(400, "7000");
        Assert.Equal("Şifre en az 12 karakter olmalıdır.",
            (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("password")[0].GetString());
    }

    [Fact]
    public async Task Login_WithCorrectPassword_SignsIn()
    {
        var (_, customerId, email) = await api.RegisterCustomerAsync();
        var client = api.CreateAnonymousClient();

        var response = await LoginAsync(client, $"  {email.ToUpperInvariant()} ", Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Giriş yapıldı.", (await response.ReadJsonAsync()).GetProperty("message").GetString());
        Assert.Equal(customerId, (await response.ReadDataAsync()).GetProperty("customerId").GetGuid());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Login_Failures_AllLookTheSame()
    {
        var (_, _, email) = await api.RegisterCustomerAsync();
        var (_, _, lockedEmail) = await api.RegisterCustomerAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(api.CreateAnonymousClient(), lockedEmail, "yanlis-sifre-123");
        }

        var wrongPassword = await ProblemAsync(await LoginAsync(api.CreateAnonymousClient(), email, "yanlis-sifre-123"));
        var unknownEmail = await ProblemAsync(await LoginAsync(api.CreateAnonymousClient(), NewEmail(), Password));
        var locked = await ProblemAsync(await LoginAsync(api.CreateAnonymousClient(), lockedEmail, Password));

        Assert.Equal((401, "7234", "E-posta veya şifre hatalı."), wrongPassword);
        Assert.Equal(wrongPassword, unknownEmail);
        Assert.Equal(wrongPassword, locked);
    }

    [Fact]
    public async Task Login_FifthWrongPassword_LocksEvenForCorrectPassword()
    {
        var (_, _, email) = await api.RegisterCustomerAsync();

        for (var i = 0; i < 4; i++)
        {
            await LoginAsync(api.CreateAnonymousClient(), email, "yanlis-sifre-123");
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(api.CreateAnonymousClient(), email, Password)).StatusCode);

        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(api.CreateAnonymousClient(), email, "yanlis-sifre-123");
        }

        await (await LoginAsync(api.CreateAnonymousClient(), email, Password)).AssertProblemAsync(401, "7234");
    }

    [Fact]
    public async Task Login_ConcurrentWrongPasswords_LocksAccount()
    {
        var (_, _, email) = await api.RegisterCustomerAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => LoginAsync(api.CreateAnonymousClient(), email, "yanlis-sifre-123")));

        await (await LoginAsync(api.CreateAnonymousClient(), email, Password)).AssertProblemAsync(401, "7234");
    }

    [Fact]
    public async Task Login_EmptyFields_Returns400()
    {
        await (await LoginAsync(api.CreateAnonymousClient(), "", "")).AssertProblemAsync(400, "7000");
    }

    [Fact]
    public async Task Me_WithoutSession_Returns401()
    {
        var response = await api.CreateAnonymousClient().GetAsync("/api/auth/me");

        await response.AssertProblemAsync(401, "7236");
        Assert.Equal("Oturum açmanız gerekiyor.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Me_ForStaff_HasNoCustomer()
    {
        var me = await (await api.Client.GetAsync("/api/auth/me")).ReadDataAsync();

        Assert.Equal(DatabaseApiFixture.StaffEmail, me.GetProperty("email").GetString());
        Assert.Equal("Staff", me.GetProperty("role").GetString());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("customerId").ValueKind);
        Assert.Equal(JsonValueKind.Null, me.GetProperty("firstName").ValueKind);
    }

    [Fact]
    public async Task Logout_ClearsCookie()
    {
        var (client, _, _) = await api.RegisterCustomerAsync();

        var response = await client.PostAsync("/api/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith("novabank.session=;"));
        await (await client.GetAsync("/api/auth/me")).AssertProblemAsync(401, "7236");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", content: null)).StatusCode);
    }

    [Fact]
    public async Task Post_WithoutCsrfHeader_Returns403()
    {
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Remove("X-NovaBank-Csrf");

        var response = await LoginAsync(client, DatabaseApiFixture.StaffEmail, DatabaseApiFixture.StaffPassword);

        await response.AssertProblemAsync(403, "7238");
        Assert.Equal("İstek doğrulanamadı.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Post_WithWrongCsrfValue_Returns403()
    {
        var client = api.CreateAnonymousClient();
        client.DefaultRequestHeaders.Remove("X-NovaBank-Csrf");
        client.DefaultRequestHeaders.Add("X-NovaBank-Csrf", "0");

        await (await LoginAsync(client, DatabaseApiFixture.StaffEmail, DatabaseApiFixture.StaffPassword))
            .AssertProblemAsync(403, "7238");
    }

    [Fact]
    public async Task Login_TooManyRequests_Returns429()
    {
        var client = api.CreateAnonymousClient(builder =>
            builder.UseSetting("Auth:RateLimit:PermitPerMinute", "3"));

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, NewEmail(), "yanlis-sifre-123")).StatusCode);
        }

        var response = await LoginAsync(client, NewEmail(), "yanlis-sifre-123");

        await response.AssertProblemAsync(429, "7235");
        Assert.Equal("Çok fazla deneme yaptınız. Lütfen biraz sonra tekrar deneyin.",
            (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Bootstrap_DoesNotCreateSecondStaff()
    {
        var client = api.CreateAnonymousClient(builder =>
        {
            builder.UseSetting("Auth:BootstrapStaff:Email", "other-admin@test.local");
            builder.UseSetting("Auth:BootstrapStaff:Password", "Other-Admin-Password");
        });

        await (await LoginAsync(client, "other-admin@test.local", "Other-Admin-Password")).AssertProblemAsync(401, "7234");
    }

    [Fact]
    public async Task Database_StoresHashNotPassword()
    {
        var (_, _, email) = await api.RegisterCustomerAsync();

        await api.ExecuteAsync(async context =>
        {
            var hash = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
                context.Users.Where(x => x.Email == email).Select(x => x.PasswordHash));
            Assert.DoesNotContain(Password, hash);
            Assert.True(hash.Length > 40);
        });
    }

    [Fact]
    public async Task Logout_RevokesStolenCookieOnServer()
    {
        var email = NewEmail();
        var client = api.CreateAnonymousClient();
        var register = await RegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var stolenCookie = register.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);

        var replayClient = api.CreateAnonymousClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", stolenCookie);

        await (await replayClient.SendAsync(request)).AssertProblemAsync(401, "7236");
    }

    [Fact]
    public async Task ChangePassword_UpdatesPasswordAndInvalidatesOtherSessions()
    {
        var email = NewEmail();
        var firstClient = api.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.Created, (await RegisterAsync(firstClient, email)).StatusCode);

        var secondClient = api.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(secondClient, email, Password)).StatusCode);

        const string newPassword = "yeni-guclu-sifre-987";
        var change = await firstClient.PostJsonAsync("/api/auth/change-password",
            JsonSerializer.Serialize(new { currentPassword = Password, newPassword }));
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        // Şifreyi değiştiren tarayıcının yeni cookie'si geçerli kalır; diğer oturum düşer.
        Assert.Equal(HttpStatusCode.OK, (await firstClient.GetAsync("/api/auth/me")).StatusCode);
        await (await secondClient.GetAsync("/api/auth/me")).AssertProblemAsync(401, "7236");

        var fresh = api.CreateAnonymousClient();
        await (await LoginAsync(fresh, email, Password)).AssertProblemAsync(401, "7234");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(fresh, email, newPassword)).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_Returns400()
    {
        var (client, _, _) = await api.RegisterCustomerAsync();

        var response = await client.PostJsonAsync("/api/auth/change-password",
            JsonSerializer.Serialize(new { currentPassword = "yanlis-mevcut-sifre", newPassword = "yeni-guclu-sifre-987" }));

        await response.AssertProblemAsync(400, "7239");
    }
}
