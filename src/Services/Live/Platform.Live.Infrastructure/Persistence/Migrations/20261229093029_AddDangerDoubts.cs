using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Live.Infrastructure.Persistence.Migrations
{
    public partial class AddDangerDoubts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "danger_doubts",
                columns: table => new
                {
                    danger_id = table.Column<Guid>(type: "uuid", nullable: false),
                    doubt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    warned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_danger_doubts", x => new { x.danger_id, x.doubt_id });
                    table.ForeignKey(
                        name: "fk_danger_doubts_dangers_danger_id",
                        column: x => x.danger_id,
                        principalTable: "dangers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "danger_doubts");
        }
    }
}
