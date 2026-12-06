using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NovaBank.Domain.Customers;
using NovaBank.Domain.Users;

namespace NovaBank.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public const string EmailIndexName = "ix_users_email";
    public const string CustomerIdIndexName = "ix_users_customer_id";

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
            // Müşteri kullanıcısının müşteri kaydı vardır, personelin yoktur.
            table.HasCheckConstraint("ck_users_role_customer",
                "(role = 'Customer' AND customer_id IS NOT NULL) OR (role = 'Staff' AND customer_id IS NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash");
        builder.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).HasConversion<string>();
        builder.Property(x => x.CustomerId).HasColumnName("customer_id");
        builder.Property(x => x.SecurityStamp).HasColumnName("security_stamp");
        builder.Property(x => x.FailedLoginCount).HasColumnName("failed_login_count");
        builder.Property(x => x.LockedUntil).HasColumnName("locked_until");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(x => x.Email).IsUnique().HasDatabaseName(EmailIndexName);
        builder.HasIndex(x => x.CustomerId).IsUnique().HasDatabaseName(CustomerIdIndexName);

        builder.HasOne<Customer>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}
