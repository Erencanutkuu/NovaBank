using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NovaBank.Api.IntegrationTests.TestControllers;

namespace NovaBank.Api.IntegrationTests.Fixtures;

// API'yi bellekte başlatır; gerçek port açılmaz.
public sealed class NovaBankApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // İlk personel oluşturma kapalı: veritabanı gerektiren testler kendi ayarını verir.
        builder.UseSetting("Auth:BootstrapStaff:Email", "");
        builder.UseSetting("Auth:BootstrapStaff:Password", "");

        // Test assembly'sindeki controller'lar varsayılan olarak keşfedilmez; burada eklenir.
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(TestResponsesController).Assembly);
            services.AddScoped<IValidator<TestRequest>, TestRequestValidator>();
            services.AddSingleton<TestWorkCounter>();
        });
    }

    // POST istekleri CSRF başlığı ister; bu factory'nin tüm client'ları gönderir.
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add("X-NovaBank-Csrf", "1");
    }
}
