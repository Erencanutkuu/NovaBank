using Microsoft.EntityFrameworkCore;
using Npgsql;
using NovaBank.Application.Customers;
using NovaBank.Infrastructure.Persistence.Configurations;
using NovaBank.Application.Users;
using NovaBank.Domain.Users;

namespace NovaBank.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(NovaBankDbContext context) : IUserRepository
{
    public async Task<User?> FindByEmailForUpdateAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("FindByEmailForUpdateAsync için önce IUnitOfWork.BeginAsync çağrılmalıdır.");
        }

        var rows = await context.Users
            .FromSql($"SELECT * FROM users WHERE email = {normalizedEmail} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return rows.SingleOrDefault();
    }

    public async Task<User?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("FindForUpdateAsync için önce IUnitOfWork.BeginAsync çağrılmalıdır.");
        }

        var rows = await context.Users
            .FromSql($"SELECT * FROM users WHERE id = {id} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return rows.SingleOrDefault();
    }

    public async Task<User?> FindByCustomerForUpdateAsync(Guid customerId, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("FindByCustomerForUpdateAsync için önce IUnitOfWork.BeginAsync çağrılmalıdır.");
        }

        var rows = await context.Users
            .FromSql($"SELECT * FROM users WHERE customer_id = {customerId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return rows.SingleOrDefault();
    }

    public Task<User?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Guid?> FindSecurityStampAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (Guid?)x.SecurityStamp)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        context.Users.Add(user);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: UserConfiguration.EmailIndexName
        })
        {
            throw CustomerErrors.EmailAlreadyExists();
        }
    }

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(x => x.Email == normalizedEmail, cancellationToken);

    public Task<bool> AnyStaffAsync(CancellationToken cancellationToken) =>
        context.Users.AnyAsync(x => x.Role == UserRole.Staff, cancellationToken);
}
