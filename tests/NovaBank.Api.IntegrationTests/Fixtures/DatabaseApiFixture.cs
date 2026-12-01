using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NovaBank.Infrastructure.Persistence;
using Serilog.Core;

namespace NovaBank.Api.IntegrationTests.Fixtures;

// API + migration'ları uygulanmış geçici PostgreSQL. Client, personel olarak giriş yapmış hazır gelir.
public sealed class DatabaseApiFixture : IAsyncLifetime
{
    public const string StaffEmail = "staff@test.local";
    public const string StaffPassword = "Staff-Password-2026";
    public const string CustomerPassword = "Musteri-Sifresi-2026";

    private readonly PostgresFixture _postgres = new();
    private readonly NovaBankApiFactory _baseFactory = new();
    private WebApplicationFactory<Program> _factory = null!;

    public CollectingSink Logs { get; } = new();

    // Personel oturumu (cookie + CSRF başlığı).
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _postgres.InitializeAsync();

        // API başlarken ilk personeli oluşturur; tablo o anda var olmalı.
        var options = new DbContextOptionsBuilder<NovaBankDbContext>().UseNpgsql(_postgres.ConnectionString).Options;
        await using (var context = new NovaBankDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        _factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:NovaBank", _postgres.ConnectionString);
            builder.UseSetting("Auth:BootstrapStaff:Email", StaffEmail);
            builder.UseSetting("Auth:BootstrapStaff:Password", StaffPassword);
            builder.UseSetting("Auth:RateLimit:PermitPerMinute", "100000"); // Testler çok sayıda giriş yapar.
            builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(Logs));
        });

        Client = await LoginAsync(StaffEmail, StaffPassword);
    }

    // Oturumsuz client; yine de CSRF başlığını gönderir. configure verilirse ayrı bir API örneği açılır (aynı veritabanı).
    public HttpClient CreateAnonymousClient(Action<IWebHostBuilder>? configure = null)
    {
        var factory = configure is null ? _factory : _factory.WithWebHostBuilder(configure);
        var client = factory.CreateClient();
        if (!client.DefaultRequestHeaders.Contains("X-NovaBank-Csrf"))
        {
            client.DefaultRequestHeaders.Add("X-NovaBank-Csrf", "1");
        }

        return client;
    }

    public async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = CreateAnonymousClient();
        var response = await client.PostJsonAsync("/api/auth/login", $$"""{"email":"{{email}}","password":"{{password}}"}""");
        response.EnsureSuccessStatusCode();
        return client;
    }

    // Yeni bir müşteri kayıt olur; dönen client o müşterinin oturumudur.
    public async Task<(HttpClient Client, Guid CustomerId, string Email)> RegisterCustomerAsync()
    {
        var client = CreateAnonymousClient();
        var email = $"{Guid.NewGuid():N}@example.com";
        var response = await client.PostJsonAsync("/api/auth/register",
            $$"""{"firstName":"Müşteri","lastName":"Deneme","email":"{{email}}","password":"{{CustomerPassword}}"}""");
        response.EnsureSuccessStatusCode();
        var customerId = (await response.ReadDataAsync()).GetProperty("customerId").GetGuid();
        return (client, customerId, email);
    }

    // Testin veritabanına doğrudan bakması gerektiğinde kullanılır.
    public async Task ExecuteAsync(Func<NovaBankDbContext, Task> action)
    {
        using var scope = _factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<NovaBankDbContext>());
    }

    public async Task DisposeAsync()
    {
        await _baseFactory.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
