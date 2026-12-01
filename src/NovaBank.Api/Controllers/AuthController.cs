using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NovaBank.Api.Auth;
using NovaBank.Api.Contracts.Responses;
using NovaBank.Application.Auth;

namespace NovaBank.Api.Controllers;

[Route("api/auth")]
public sealed class AuthController(
    AuthService auth,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator) : ApiControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType<ApiResponse<MeDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        var me = await auth.RegisterAsync(request, cancellationToken);
        await HttpContext.SignInAsync(me);

        return CreatedResponse(nameof(Me), null, me, "Kayıt tamamlandı.");
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType<ApiResponse<MeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        await loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        var me = await auth.LoginAsync(request, cancellationToken);
        await HttpContext.SignInAsync(me);

        return OkResponse(me, "Giriş yapıldı.");
    }

    // Oturum yoksa da başarılıdır: çıkış her durumda cookie'yi siler.
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpGet("me")]
    [ProducesResponseType<ApiResponse<MeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        OkResponse(await auth.GetMeAsync(cancellationToken));
}
