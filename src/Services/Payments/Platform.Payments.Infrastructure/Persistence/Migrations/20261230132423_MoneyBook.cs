using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Platform.Payments.Infrastructure.Book;
using Platform.Persistence;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    public partial class MoneyBook : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_kind = table.Column<string>(type: "text", nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    booked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bookings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "booking_lines",
                columns: table => new
                {
                    number = table.Column<int>(type: "integer", nullable: false),
                    booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "text", nullable: false),
                    owner = table.Column<Guid>(type: "uuid", nullable: true),
                    paisa = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_booking_lines", x => new { x.booking_id, x.number });
                    table.ForeignKey(
                        name: "fk_booking_lines_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_booking_lines_purpose_owner",
                table: "booking_lines",
                columns: new[] { "purpose", "owner" })
                .Annotation("Npgsql:IndexInclude", new[] { "paisa" });

            migrationBuilder.CreateIndex(
                name: "ix_bookings_booked_at",
                table: "bookings",
                column: "booked_at");

            migrationBuilder.CreateIndex(
                name: "ix_bookings_subject_kind_subject_id_kind",
                table: "bookings",
                columns: new[] { "subject_kind", "subject_id", "kind" },
                unique: true);

            migrationBuilder.KeepBalanced();
            migrationBuilder.RefuseEditing("bookings");
            migrationBuilder.RefuseEditing("booking_lines");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AllowEditing("booking_lines");
            migrationBuilder.AllowEditing("bookings");
            migrationBuilder.StopBalancing();

            migrationBuilder.DropTable(
                name: "booking_lines");

            migrationBuilder.DropTable(
                name: "bookings");
        }
    }
}
