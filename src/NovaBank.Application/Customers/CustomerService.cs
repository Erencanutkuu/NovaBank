using NovaBank.Application.Common;
using NovaBank.Domain.Customers;

namespace NovaBank.Application.Customers;

public sealed class CustomerService(ICustomerRepository customers, AccessPolicy access, TimeProvider timeProvider)
{
    public async Task<CustomerDto> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = Customer.Create(
            request.FirstName, request.LastName, request.Email, timeProvider.GetUtcNowInMicroseconds());

        // Olağan durum burada yakalanır; aynı anda gelen istekleri veritabanındaki benzersiz index yakalar.
        if (await customers.EmailExistsAsync(customer.Email, cancellationToken))
        {
            throw CustomerErrors.EmailAlreadyExists();
        }

        await customers.AddAsync(customer, cancellationToken);

        return CustomerDto.From(customer);
    }

    public async Task<CustomerDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        access.EnsureCanAccessCustomer(id);

        var customer = await customers.FindAsync(id, cancellationToken) ?? throw CustomerErrors.NotFound();

        return CustomerDto.From(customer);
    }

    public async Task<PagedResult<CustomerDto>> ListAsync(ListCustomersRequest request, CancellationToken cancellationToken)
    {
        var query = request.NormalizedQuery();
        var items = await customers.ListAsync(request.GetSkip(), request.PageSize, query, cancellationToken);
        var totalCount = await customers.CountAsync(query, cancellationToken);

        return new PagedResult<CustomerDto>(
            items.Select(CustomerDto.From).ToList(), request.Page, request.PageSize, totalCount);
    }
}
