using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class SecondLocks : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "second_locks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    turned_on_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    spare_code_hashes = table.Column<string[]>(type: "text[]", nullable: false),
                    last_code_step = table.Column<long>(type: "bigint", nullable: false),
                    failed_tries = table.Column<int>(type: "integer", nullable: false),
                    paused_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    backup_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    backup_index = table.Column<byte[]>(type: "bytea", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_second_locks", x => x.id);
                    table.ForeignKey(
                        name: "fk_second_locks_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_second_locks_account_id",
                table: "second_locks",
                column: "account_id",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "second_locks");
        }
    }
}
