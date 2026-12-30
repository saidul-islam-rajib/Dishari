using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Support.Infrastructure.Persistence.Migrations
{
    public partial class EmergencyContacts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contact_asks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number_index = table.Column<byte[]>(type: "bytea", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_stop = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_contact_asks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "emergency_contacts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    number_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    number_index = table.Column<byte[]>(type: "bytea", nullable: false),
                    stop_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    stop_index = table.Column<byte[]>(type: "bytea", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    code_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    tries_left = table.Column<int>(type: "integer", nullable: false),
                    asked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    code_ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    language = table.Column<string>(type: "text", nullable: false),
                    asked_by_content = table.Column<byte[]>(type: "bytea", nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_emergency_contacts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contact_asks_account_id_at",
                table: "contact_asks",
                columns: new[] { "account_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_contact_asks_number_index_at",
                table: "contact_asks",
                columns: new[] { "number_index", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_contacts_account_id_number_index",
                table: "emergency_contacts",
                columns: new[] { "account_id", "number_index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_emergency_contacts_stop_index",
                table: "emergency_contacts",
                column: "stop_index",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contact_asks");

            migrationBuilder.DropTable(
                name: "emergency_contacts");
        }
    }
}
