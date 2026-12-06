using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NovaBank.Api.IntegrationTests.Fixtures;
using NovaBank.Infrastructure.Persistence;

namespace NovaBank.Api.IntegrationTests;

// İlk personel oluşturma: ayar yoksa hiçbir kullanıcı oluşmaz. Ayrı, boş bir veritabanı kullanır.
public sealed class BootstrapTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Bootstrap_WithoutConfig_CreatesNothing()
    {
        var options = new DbContextOptionsBuilder<NovaBankDbContext>().UseNpgsql(postgres.ConnectionString).Options;
        await using (var context = new NovaBankDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        await using var factory = new NovaBankApiFactory().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:NovaBank", postgres.ConnectionString));

        Assert.Equal(System.Net.HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/health")).StatusCode);

        using var scope = factory.Services.CreateScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<NovaBankDbContext>().Users.CountAsync());
    }
}
