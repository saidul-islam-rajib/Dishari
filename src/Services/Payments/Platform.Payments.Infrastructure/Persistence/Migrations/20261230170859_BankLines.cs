using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    public partial class BankLines : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "by_hand",
                table: "refunds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "by_hand",
                table: "charge_tries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "reference",
                table: "charge_tries",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "bank_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bank_number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    paisa = table.Column<long>(type: "bigint", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                    added_by = table.Column<Guid>(type: "uuid", nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_by = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bank_lines", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_charge_tries_reference",
                table: "charge_tries",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bank_lines_bank_number",
                table: "bank_lines",
                column: "bank_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bank_lines_state_day",
                table: "bank_lines",
                columns: new[] { "state", "day" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bank_lines");

            migrationBuilder.DropIndex(
                name: "ix_charge_tries_reference",
                table: "charge_tries");

            migrationBuilder.DropColumn(
                name: "by_hand",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "by_hand",
                table: "charge_tries");

            migrationBuilder.DropColumn(
                name: "reference",
                table: "charge_tries");
        }
    }
}
