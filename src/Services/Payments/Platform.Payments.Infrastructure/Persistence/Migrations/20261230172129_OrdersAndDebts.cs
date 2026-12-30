using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Payments.Infrastructure.Persistence.Migrations
{
    public partial class OrdersAndDebts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "debt_stands",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_over = table.Column<bool>(type: "boolean", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_debt_stands", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "earner_fines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    earner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paisa = table.Column<long>(type: "bigint", nullable: false),
                    given_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "text", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_earner_fines", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "finished_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    earner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_cash = table.Column<bool>(type: "boolean", nullable: false),
                    fines_paisa = table.Column<long>(type: "bigint", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: true),
                    check = table.Column<string>(type: "text", nullable: false),
                    booked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payout_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    company_part = table.Column<long>(type: "bigint", nullable: false),
                    fee = table.Column<long>(type: "bigint", nullable: false),
                    fine_credit = table.Column<long>(type: "bigint", nullable: false),
                    price = table.Column<long>(type: "bigint", nullable: false),
                    tip = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_finished_orders", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "payer_fines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paisa = table.Column<long>(type: "bigint", nullable: false),
                    goes_to = table.Column<Guid>(type: "uuid", nullable: true),
                    share_paisa = table.Column<long>(type: "bigint", nullable: false),
                    taken_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    payout_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payer_fines", x => x.id);
                    table.ForeignKey(
                        name: "fk_payer_fines_finished_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "finished_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_earner_fines_earner_id_state_given_at",
                table: "earner_fines",
                columns: new[] { "earner_id", "state", "given_at" });

            migrationBuilder.CreateIndex(
                name: "ix_finished_orders_earner_id_finished_at",
                table: "finished_orders",
                columns: new[] { "earner_id", "finished_at" });

            migrationBuilder.CreateIndex(
                name: "ix_finished_orders_kind_order_id",
                table: "finished_orders",
                columns: new[] { "kind", "order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_finished_orders_payer_id_finished_at",
                table: "finished_orders",
                columns: new[] { "payer_id", "finished_at" });

            migrationBuilder.CreateIndex(
                name: "ix_finished_orders_payout_id",
                table: "finished_orders",
                column: "payout_id");

            migrationBuilder.CreateIndex(
                name: "ix_payer_fines_goes_to_taken_at",
                table: "payer_fines",
                columns: new[] { "goes_to", "taken_at" });

            migrationBuilder.CreateIndex(
                name: "ix_payer_fines_order_id",
                table: "payer_fines",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_payer_fines_payout_id",
                table: "payer_fines",
                column: "payout_id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "debt_stands");

            migrationBuilder.DropTable(
                name: "earner_fines");

            migrationBuilder.DropTable(
                name: "payer_fines");

            migrationBuilder.DropTable(
                name: "finished_orders");
        }
    }
}
