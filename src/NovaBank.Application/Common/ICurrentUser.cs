using NovaBank.Domain.Users;

namespace NovaBank.Application.Common;

// İsteği yapan, giriş yapmış kullanıcı. API katmanı oturumdan doldurur.
// Oturumsuz adreslerde kullanılmaz; okunursa InvalidOperationException fırlatır.
public interface ICurrentUser
{
    Guid UserId { get; }
    UserRole Role { get; }
    Guid? CustomerId { get; } // Yalnız müşteride dolu.
    bool IsStaff { get; }
}
