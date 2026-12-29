using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class CodesInWhatsApp : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                update code_requests set channel = 'WhatsApp' where channel = 'Chat';
                update settings set key = 'codes.whatsapp_on' where key = 'codes.chat_on';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                update code_requests set channel = 'Chat' where channel = 'WhatsApp';
                update settings set key = 'codes.chat_on' where key = 'codes.whatsapp_on';
                """);
        }
    }
}
