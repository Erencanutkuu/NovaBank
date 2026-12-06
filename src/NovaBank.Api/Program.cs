using NovaBank.Api.Auth;
using NovaBank.Api.Background;
using NovaBank.Api.ExceptionHandlers;
using NovaBank.Api.Extensions;
using NovaBank.Application;
using NovaBank.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiLogging(builder.Configuration); // Serilog
builder.Services.AddApiControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>(); // Hata yanıtını oluşturacak handler'ı kaydeder.
builder.Services.AddProblemDetails(); // Standart hata yanıtı desteğini ekler.
builder.Services.AddApplication(); // Validator'ları kaydeder.
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiHealthChecks();
builder.Services.AddApiDocumentation(); // Swagger
builder.Services.AddApiAuth(builder.Configuration, builder.Environment); // Oturum, yetki, CSRF, rate limit
builder.Services.AddApiForwardedHeaders(builder.Configuration); // Güvenilen proxy'lerden gerçek istemci IP'si
builder.Services.Configure<IdempotencyCleanupOptions>(builder.Configuration.GetSection(IdempotencyCleanupOptions.SectionName));
builder.Services.AddHostedService<IdempotencyCleanupService>();
var app = builder.Build();

app.UseForwardedHeaders(); // En dışta: loglar ve rate limit gerçek istemci IP'sini görsün.
app.UseApiRequestLogging(); // Hata cevabının son status kodunu da görür.
app.UseExceptionHandler(); // Asıl yakalayan: yakalanmamış exception'ı GlobalExceptionHandler'a iletir.

app.UseApiDocumentation(); // Swagger yalnızca Development'ta açılır.
app.UseApiAuth();

// Aksi belirtilmedikçe ([AllowAnonymous]) her controller adresi oturum ister.
// Eşleşmeyen adresler yine 404 döner.
app.MapControllers().RequireAuthorization();

app.MapApiHealthChecks();

await app.EnsureBootstrapStaffAsync(); // Ayar varsa ve hiç personel yoksa ilk personel.
app.Run();

// Entegrasyon testlerinin (WebApplicationFactory<Program>) uygulamayı başlatabilmesi için Program'ı görünür yapar.
public partial class Program { }
