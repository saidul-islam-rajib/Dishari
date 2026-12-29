using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Platform.Persistence;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class KeepAuditRecords : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    by = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    target = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    failures = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_records", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_records_by_id",
                table: "audit_records",
                columns: new[] { "by", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_records_target_id",
                table: "audit_records",
                columns: new[] { "target", "id" });

            migrationBuilder.RefuseEditing("audit_records");
            migrationBuilder.RefuseEditing("setting_changes");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AllowEditing("setting_changes");
            migrationBuilder.AllowEditing("audit_records");

            migrationBuilder.DropTable(
                name: "audit_records");
        }
    }
}
