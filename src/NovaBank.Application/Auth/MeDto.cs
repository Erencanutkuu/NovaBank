using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Application.Auth;

// Giriş yapmış kullanıcı. Ad ve soyad yalnız müşteride dolu.
public sealed record MeDto(
    Guid Id, string Email, string Role, Guid? CustomerId, string? FirstName, string? LastName)
{
    public static MeDto From(User user, Customer? customer) => new(
        user.Id, user.Email, user.Role.ToString(), user.CustomerId, customer?.FirstName, customer?.LastName);
}
