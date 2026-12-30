using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    public partial class DailyCheck : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "bank_lines",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "checked_days",
                columns: table => new
                {
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    payments = table.Column<int>(type: "integer", nullable: false),
                    differences = table.Column<int>(type: "integer", nullable: false),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_checked_days", x => x.day);
                });

            migrationBuilder.CreateTable(
                name: "differences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    reference = table.Column<string>(type: "text", nullable: false),
                    book_paisa = table.Column<long>(type: "bigint", nullable: false),
                    other_paisa = table.Column<long>(type: "bigint", nullable: false),
                    found_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    closed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_differences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "money_stands",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_low = table.Column<bool>(type: "boolean", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_money_stands", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bank_lines_note",
                table: "bank_lines",
                column: "note",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_differences_day",
                table: "differences",
                column: "day",
                filter: "closed_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_differences_reference",
                table: "differences",
                column: "reference",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "checked_days");

            migrationBuilder.DropTable(
                name: "differences");

            migrationBuilder.DropTable(
                name: "money_stands");

            migrationBuilder.DropIndex(
                name: "ix_bank_lines_note",
                table: "bank_lines");

            migrationBuilder.DropColumn(
                name: "note",
                table: "bank_lines");
        }
    }
}
