using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using NovaBank.Api.Http;
using NovaBank.Application.Auth;
using NovaBank.Application.Common;
using NovaBank.Application.Constants;
using NovaBank.Domain.Users;

namespace NovaBank.Api.Auth;

public static class AuthExtensions
{
    public const string CookieName = "novabank.session";
    public const string CsrfHeader = "X-NovaBank-Csrf";
    public const string AuthRateLimitPolicy = "auth";
    public const string StaffRole = nameof(UserRole.Staff);
    public const string SecurityStampClaim = "security_stamp";

    public static IServiceCollection AddApiAuth(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddSingleton<IAuthAuditLogger, AuthAuditLogger>();

        // Data Protection anahtarları yapılandırılmışsa kalıcı dizine yazılır; container yeniden başlayınca oturumlar düşmez.
        var dataProtection = services.AddDataProtection().SetApplicationName("NovaBank");
        var keysDirectory = configuration["Auth:DataProtection:KeysDirectory"];
        if (!string.IsNullOrWhiteSpace(keysDirectory))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
        }

        // Varsayılan kapalı. Yalnız HTTPS'siz yerel test ortamı (E2E) açar; production'da verilmemelidir.
        var allowInsecureHttp = configuration.GetValue("Auth:Cookie:AllowInsecureHttp", false);

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true; // JavaScript okuyamaz: XSS ile oturum çalınamaz.
                options.Cookie.SameSite = SameSiteMode.Strict; // Başka siteden gelen istekte gönderilmez.
                options.Cookie.Path = "/";
                // Yerelde http kullanılır; diğer ortamlarda cookie yalnız HTTPS ile gider.
                options.Cookie.SecurePolicy = environment.IsDevelopment() || allowInsecureHttp
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.SlidingExpiration = true; // İşlem yapıldıkça süre uzar.

                // Varsayılan davranış giriş sayfasına yönlendirmek; API'de hata gövdesi dönülür.
                options.Events.OnRedirectToLogin = context => ApiProblem.WriteAsync(
                    context.HttpContext, StatusCodes.Status401Unauthorized, ErrorCodes.Unauthenticated,
                    "Oturum açmanız gerekiyor.");
                options.Events.OnRedirectToAccessDenied = context => ApiProblem.WriteAsync(
                    context.HttpContext, StatusCodes.Status403Forbidden, ErrorCodes.Forbidden,
                    "Bu işlem için yetkiniz yok.");

                // Her istekte cookie'deki security_stamp veritabanıyla karşılaştırılır:
                // çıkış veya şifre değişimi sonrası eski/çalınmış cookie'ler sunucuda reddedilir.
                options.Events.OnValidatePrincipal = async context =>
                {
                    var userIdText = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var stampText = context.Principal?.FindFirstValue(SecurityStampClaim);

                    if (!Guid.TryParse(userIdText, out var userId) || !Guid.TryParse(stampText, out var stamp))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                        return;
                    }

                    var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
                    if (!await auth.IsSecurityStampValidAsync(userId, stamp, context.HttpContext.RequestAborted))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                };
            });

        // Varsayılan politika: oturum açmış kullanıcı. Program'da tüm controller'lara uygulanır.
        services.AddAuthorization();

        var permitPerMinute = configuration.GetValue("Auth:RateLimit:PermitPerMinute", 10);
        services.AddRateLimiter(options =>
        {
            // Giriş ve kayıt: IP (IPv6 için /64 ön eki) başına dakikada sınırlı deneme.
            options.AddPolicy(AuthRateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientIpPartitioner.GetPartitionKey(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
            options.OnRejected = (context, _) => new ValueTask(ApiProblem.WriteAsync(
                context.HttpContext, StatusCodes.Status429TooManyRequests, ErrorCodes.TooManyRequests,
                "Çok fazla deneme yaptınız. Lütfen biraz sonra tekrar deneyin."));
        });

        return services;
    }

    public static WebApplication UseApiAuth(this WebApplication app)
    {
        app.UseCsrfProtection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        return app;
    }

    // Veri değiştiren her istek özel bir başlık taşımalı. Başka bir sitedeki form veya bağlantı bu başlığı ekleyemez;
    // SameSite=Strict cookie'ye ek ikinci bir koruma katmanıdır.
    private static void UseCsrfProtection(this WebApplication app) =>
        app.Use(async (context, next) =>
        {
            var method = context.Request.Method;
            var safe = HttpMethods.IsGet(method) || HttpMethods.IsHead(method) ||
                       HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);

            if (!safe && context.Request.Headers[CsrfHeader] != "1")
            {
                await ApiProblem.WriteAsync(
                    context, StatusCodes.Status403Forbidden, ErrorCodes.CsrfFailed, "İstek doğrulanamadı.");
                return;
            }

            await next();
        });

    public static async Task EnsureBootstrapStaffAsync(this WebApplication app)
    {
        var email = app.Configuration["Auth:BootstrapStaff:Email"];
        var password = app.Configuration["Auth:BootstrapStaff:Password"];

        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AuthService>()
            .EnsureBootstrapStaffAsync(email, password, app.Environment.IsDevelopment(), CancellationToken.None);
    }

    public static Task SignInAsync(this HttpContext context, AuthSession session)
    {
        var me = session.Me;
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, me.Id.ToString()),
            new(ClaimTypes.Role, me.Role),
            new(SecurityStampClaim, session.SecurityStamp.ToString("N"))
        };

        if (me.CustomerId is { } customerId)
        {
            claims.Add(new Claim(HttpCurrentUser.CustomerIdClaim, customerId.ToString()));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
