using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class CodesByEmail : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "number_index",
                table: "code_requests",
                newName: "contact_index");

            migrationBuilder.RenameColumn(
                name: "number_content",
                table: "code_requests",
                newName: "contact_content");

            migrationBuilder.RenameIndex(
                name: "ix_code_requests_number_index_requested_at",
                table: "code_requests",
                newName: "ix_code_requests_contact_index_requested_at");

            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "code_requests",
                type: "text",
                nullable: false,
                defaultValue: "Number");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "kind",
                table: "code_requests");

            migrationBuilder.RenameColumn(
                name: "contact_index",
                table: "code_requests",
                newName: "number_index");

            migrationBuilder.RenameColumn(
                name: "contact_content",
                table: "code_requests",
                newName: "number_content");

            migrationBuilder.RenameIndex(
                name: "ix_code_requests_contact_index_requested_at",
                table: "code_requests",
                newName: "ix_code_requests_number_index_requested_at");
        }
    }
}
