using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddFileTimes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "owner_id",
                table: "uploads",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "uploads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "first_copy_gone_at",
                table: "uploads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "kept_since",
                table: "uploads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "proves_hole_id",
                table: "uploads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_uploads_proves_hole_id",
                table: "uploads",
                column: "proves_hole_id");

            migrationBuilder.CreateIndex(
                name: "ix_uploads_state",
                table: "uploads",
                column: "state",
                filter: "state <> 'Deleted'");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_uploads_proves_hole_id",
                table: "uploads");

            migrationBuilder.DropIndex(
                name: "ix_uploads_state",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "first_copy_gone_at",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "kept_since",
                table: "uploads");

            migrationBuilder.DropColumn(
                name: "proves_hole_id",
                table: "uploads");

            migrationBuilder.AlterColumn<Guid>(
                name: "owner_id",
                table: "uploads",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
