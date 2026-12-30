using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    public partial class Refunds : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "by_hand",
                table: "refunds");

            migrationBuilder.AlterColumn<Guid>(
                name: "try_id",
                table: "refunds",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "charge_id",
                table: "refunds",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "asked_by",
                table: "refunds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decided_at",
                table: "refunds",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "decided_by",
                table: "refunds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "refunds",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "order_id",
                table: "refunds",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "reason",
                table: "refunds",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "route",
                table: "refunds",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_refunds_order_id",
                table: "refunds",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_refunds_person_id_made_at",
                table: "refunds",
                columns: new[] { "person_id", "made_at" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_refunds_order_id",
                table: "refunds");

            migrationBuilder.DropIndex(
                name: "ix_refunds_person_id_made_at",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "asked_by",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "decided_at",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "decided_by",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "order_id",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "reason",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "route",
                table: "refunds");

            migrationBuilder.AlterColumn<Guid>(
                name: "try_id",
                table: "refunds",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "charge_id",
                table: "refunds",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "by_hand",
                table: "refunds",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
