using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class AccountEmails : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "email_content",
                table: "accounts",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "email_index",
                table: "accounts",
                type: "bytea",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_accounts_email_index",
                table: "accounts",
                column: "email_index",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_accounts_email_index",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "email_content",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "email_index",
                table: "accounts");
        }
    }
}
