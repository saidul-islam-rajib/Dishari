using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class AddAges : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "purpose",
                table: "code_requests",
                type: "text",
                nullable: false,
                defaultValue: "OwnNumber");

            migrationBuilder.CreateTable(
                name: "account_ages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    adult_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    stated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    guardian_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    guardian_index = table.Column<byte[]>(type: "bytea", nullable: true),
                    guardian_agreed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_ages", x => x.id);
                    table.ForeignKey(
                        name: "fk_account_ages_accounts_id",
                        column: x => x.id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_account_ages_adult_at",
                table: "account_ages",
                column: "adult_at");

            migrationBuilder.CreateIndex(
                name: "ix_account_ages_guardian_index",
                table: "account_ages",
                column: "guardian_index");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_ages");

            migrationBuilder.DropColumn(
                name: "purpose",
                table: "code_requests");
        }
    }
}
