using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NovaBank.Application.Common;
using NovaBank.Application.Customers;
using NovaBank.Infrastructure.Persistence.Configurations;

namespace NovaBank.Infrastructure.Persistence;

public sealed class UnitOfWork(NovaBankDbContext context) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken cancellationToken) =>
        new UnitOfWorkTransaction(context, await context.Database.BeginTransactionAsync(cancellationToken));

    private sealed class UnitOfWorkTransaction(
        NovaBankDbContext context, IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public async Task CommitAsync(CancellationToken cancellationToken)
        {
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CustomerConfiguration.EmailIndexName or UserConfiguration.EmailIndexName
            })
            {
                throw CustomerErrors.EmailAlreadyExists();
            }

            await transaction.CommitAsync(cancellationToken);
        }

        // Onaylanmamış işlem burada geri alınır.
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
