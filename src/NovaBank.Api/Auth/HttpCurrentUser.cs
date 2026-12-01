using System.Security.Claims;
using NovaBank.Application.Common;
using NovaBank.Domain.Users;

namespace NovaBank.Api.Auth;

// Oturum cookie'sindeki claim'lerden okunur. Değerler ilk kullanıldıklarında okunur;
// oturumsuz bir adreste okunursa programlama hatası sayılır.
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string CustomerIdClaim = "customer_id";

    private ClaimsPrincipal Principal =>
        accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
            ? user
            : throw new InvalidOperationException("Oturum açmış kullanıcı yok.");

    public Guid UserId => Guid.Parse(Principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public UserRole Role => Enum.Parse<UserRole>(Principal.FindFirstValue(ClaimTypes.Role)!);

    public Guid? CustomerId =>
        Principal.FindFirstValue(CustomerIdClaim) is { } value ? Guid.Parse(value) : null;

    public bool IsStaff => Role == UserRole.Staff;
}
