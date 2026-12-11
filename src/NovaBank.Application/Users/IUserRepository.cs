using NovaBank.Domain.Users;

namespace NovaBank.Application.Users;

public interface IUserRepository
{
    // Satırı açık IUnitOfWork işlemi bitene kadar kilitler: eşzamanlı yanlış şifre denemeleri sayacı kaçırmaz.
    Task<User?> FindByEmailForUpdateAsync(string normalizedEmail, CancellationToken cancellationToken);

    // Satırı açık IUnitOfWork işlemi bitene kadar kilitler (şifre değişimi ve oturum iptali için).
    Task<User?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);

    // Müşteriye bağlı kullanıcıyı açık IUnitOfWork işlemi bitene kadar kilitler.
    Task<User?> FindByCustomerForUpdateAsync(Guid customerId, CancellationToken cancellationToken);

    Task<User?> FindAsync(Guid id, CancellationToken cancellationToken);

    // Oturum doğrulaması için yalnızca security_stamp sütununu okur.
    Task<Guid?> FindSecurityStampAsync(Guid id, CancellationToken cancellationToken);

    // Hemen yazar. E-posta başka bir istekle aynı anda kaydedildiyse EmailAlreadyExists fırlatır.
    Task AddAsync(User user, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> AnyStaffAsync(CancellationToken cancellationToken);
}
