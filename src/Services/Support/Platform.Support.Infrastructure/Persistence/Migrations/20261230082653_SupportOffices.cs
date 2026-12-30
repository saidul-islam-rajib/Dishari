using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    public partial class SupportOffices : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "visit_numbers",
                startValue: 101L);

            migrationBuilder.CreateTable(
                name: "support_offices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    address = table.Column<string>(type: "text", nullable: false),
                    hours = table.Column<string>(type: "jsonb", nullable: false),
                    closed_on = table.Column<DateOnly[]>(type: "date[]", nullable: false),
                    visits_at_once = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_support_offices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "office_visits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<long>(type: "bigint", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    office_id = table.Column<Guid>(type: "uuid", nullable: false),
                    starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    about_content = table.Column<byte[]>(type: "bytea", nullable: true),
                    state = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_office_visits", x => x.id);
                    table.ForeignKey(
                        name: "fk_office_visits_support_offices_office_id",
                        column: x => x.office_id,
                        principalTable: "support_offices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_office_visits_account_id_starts_at",
                table: "office_visits",
                columns: new[] { "account_id", "starts_at" });

            migrationBuilder.CreateIndex(
                name: "ix_office_visits_number",
                table: "office_visits",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_office_visits_office_id_starts_at",
                table: "office_visits",
                columns: new[] { "office_id", "starts_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "office_visits");

            migrationBuilder.DropTable(
                name: "support_offices");

            migrationBuilder.DropSequence(
                name: "visit_numbers");
        }
    }
}
