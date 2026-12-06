using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NovaBank.Application.Accounts;
using NovaBank.Application.Auth;
using NovaBank.Application.Common;
using NovaBank.Application.Customers;
using NovaBank.Application.Transactions;
using NovaBank.Application.Transfers;

namespace NovaBank.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Bu projedeki tüm AbstractValidator<T> sınıflarını IValidator<T> olarak kaydeder.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<CustomerService>();
        services.AddScoped<AccountService>();
        services.AddScoped<TransactionService>();
        services.AddScoped<IdempotencyGuard>();
        services.AddScoped<TransferService>();
        services.AddScoped<AuthService>();
        services.AddScoped<AccessPolicy>();

        return services;
    }
}
