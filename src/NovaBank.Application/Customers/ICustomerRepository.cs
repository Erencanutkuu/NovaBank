using NovaBank.Domain.Customers;

namespace NovaBank.Application.Customers;

public interface ICustomerRepository
{
    // E-posta başka bir istekle aynı anda kaydedildiyse EmailAlreadyExists kodlu BusinessException fırlatır.
    Task AddAsync(Customer customer, CancellationToken cancellationToken);

    Task<Customer?> FindAsync(Guid id, CancellationToken cancellationToken);

    // Satırı açık IUnitOfWork işlemi bitene kadar kilitler.
    Task<Customer?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);

    // En yeni müşteri önce gelir; query verilmişse ad, soyad veya e-postada arar.
    Task<IReadOnlyList<Customer>> ListAsync(int skip, int take, string? query, CancellationToken cancellationToken);

    Task<int> CountAsync(string? query, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);
}
