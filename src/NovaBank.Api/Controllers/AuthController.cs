using System.Security.Claims;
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
    IValidator<LoginRequest> loginValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator) : ApiControllerBase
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

        var session = await auth.RegisterAsync(request, cancellationToken);
        await HttpContext.SignInAsync(session);

        return CreatedResponse(nameof(Me), null, session.Me, "Kayıt tamamlandı.");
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

        var session = await auth.LoginAsync(request, cancellationToken);
        await HttpContext.SignInAsync(session);

        return OkResponse(session.Me, "Giriş yapıldı.");
    }

    // Oturum yoksa da başarılıdır: çıkış cookie'yi siler, oturum açıksa sunucudaki security_stamp'i de yeniler.
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true &&
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await auth.RevokeSessionAsync(userId, cancellationToken);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpPost("change-password")]
    [EnableRateLimiting(AuthExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType<ApiResponse<MeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await changePasswordValidator.ValidateAndThrowAsync(request, cancellationToken);

        var session = await auth.ChangePasswordAsync(request, cancellationToken);
        await HttpContext.SignInAsync(session);

        return OkResponse(session.Me, "Şifre değiştirildi.");
    }

    [HttpGet("me")]
    [ProducesResponseType<ApiResponse<MeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        OkResponse(await auth.GetMeAsync(cancellationToken));
}
