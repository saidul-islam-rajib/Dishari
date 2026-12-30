using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class CodesSentAt : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_code_requests_sent_at",
                table: "code_requests",
                column: "sent_at");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_code_requests_sent_at",
                table: "code_requests");
        }
    }
}
