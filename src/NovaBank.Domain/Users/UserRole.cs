namespace NovaBank.Domain.Users;

public enum UserRole
{
    Customer, // Yalnız kendi müşteri kaydını ve hesaplarını yönetir.
    Staff // Banka personeli: tüm müşteriler.
}
