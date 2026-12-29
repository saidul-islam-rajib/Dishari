using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class AddStaff : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_sessions_phones_phone_id",
                table: "sessions");

            migrationBuilder.AlterColumn<Guid>(
                name: "phone_id",
                table: "sessions",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<bool>(
                name: "two_steps",
                table: "sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "staff",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_signed_in_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invitation_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                    invitation_ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    second_step_secret = table.Column<byte[]>(type: "bytea", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: true),
                    spare_code_hashes = table.Column<string[]>(type: "text[]", nullable: false),
                    last_code_step = table.Column<long>(type: "bigint", nullable: false),
                    failed_tries = table.Column<int>(type: "integer", nullable: false),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff", x => x.id);
                    table.ForeignKey(
                        name: "fk_staff_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_staff_account_id",
                table: "staff",
                column: "account_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_invitation_hash",
                table: "staff",
                column: "invitation_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_joined_at",
                table: "staff",
                column: "joined_at");

            migrationBuilder.AddForeignKey(
                name: "fk_sessions_phones_phone_id",
                table: "sessions",
                column: "phone_id",
                principalTable: "phones",
                principalColumn: "id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_sessions_phones_phone_id",
                table: "sessions");

            migrationBuilder.DropTable(
                name: "staff");

            migrationBuilder.DropColumn(
                name: "two_steps",
                table: "sessions");

            migrationBuilder.AlterColumn<Guid>(
                name: "phone_id",
                table: "sessions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_sessions_phones_phone_id",
                table: "sessions",
                column: "phone_id",
                principalTable: "phones",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
