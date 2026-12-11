using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NovaBank.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountDailyOutgoingLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "daily_outgoing_limit",
                table: "accounts",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 1000000m);

            migrationBuilder.AddCheckConstraint(
                name: "ck_accounts_daily_outgoing_limit",
                table: "accounts",
                sql: "daily_outgoing_limit > 0 AND daily_outgoing_limit <= 1000000.00");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_accounts_daily_outgoing_limit",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "daily_outgoing_limit",
                table: "accounts");
        }
    }
}
