using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Evidence.Infrastructure.Persistence.Migrations
{
    public partial class AddFraudSigns : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "phone_metres",
                table: "reports",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "pretended",
                table: "reports",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string[]>(
                name: "signs",
                table: "reports",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "phone_metres",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "pretended",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "signs",
                table: "reports");
        }
    }
}
