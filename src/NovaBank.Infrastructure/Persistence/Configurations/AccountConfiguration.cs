using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaBank.Domain.Accounts;
using NovaBank.Domain.Customers;

namespace NovaBank.Infrastructure.Persistence.Configurations;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts", table =>
        {
            table.HasCheckConstraint("ck_accounts_balance", "balance >= 0");
            // Account.MaxBalance ile aynı sınır: kod bir hata yapsa bile veritabanı bunu aşmaz.
            table.HasCheckConstraint("ck_accounts_balance_max", "balance <= 999999999999.99");
            table.HasCheckConstraint("ck_accounts_daily_outgoing_limit",
                "daily_outgoing_limit > 0 AND daily_outgoing_limit <= 1000000.00");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.CustomerId).HasColumnName("customer_id");
        builder.Property(x => x.Iban).HasColumnName("iban").HasMaxLength(Iban.Length)
            .HasConversion(iban => iban.Value, value => Iban.Parse(value));
        builder.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).HasConversion<string>();
        builder.Property(x => x.Balance).HasColumnName("balance").HasPrecision(18, 2);
        builder.Property(x => x.DailyOutgoingLimit).HasColumnName("daily_outgoing_limit")
            .HasPrecision(18, 2).HasDefaultValue(Account.DefaultDailyOutgoingLimit);
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).HasConversion<string>();
        builder.Property(x => x.OpenedAt).HasColumnName("opened_at");
        builder.Property(x => x.ClosedAt).HasColumnName("closed_at");

        // PostgreSQL'in her güncellemede değişen gizli sütunu; eşzamanlı değişikliği yakalar.
        builder.Property<uint>("xmin").IsRowVersion();

        builder.HasIndex(x => x.Iban).IsUnique().HasDatabaseName("ix_accounts_iban");
        builder.HasIndex(x => x.CustomerId).HasDatabaseName("ix_accounts_customer_id");

        // Hesabı olan müşteri silinemez.
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}
