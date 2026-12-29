using System;
using Microsoft.EntityFrameworkCore.Migrations;


namespace Platform.Accounts.Infrastructure.Persistence.Migrations
{
    public partial class BlockedContacts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "blocked_numbers", newName: "blocked_contacts");
            migrationBuilder.RenameColumn(name: "number_index", table: "blocked_contacts", newName: "contact_index");
            migrationBuilder.RenameIndex(name: "ix_blocked_numbers_account_id", table: "blocked_contacts", newName: "ix_blocked_contacts_account_id");
            migrationBuilder.Sql("alter table blocked_contacts rename constraint pk_blocked_numbers to pk_blocked_contacts;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "blocked_contacts", newName: "blocked_numbers");
            migrationBuilder.RenameColumn(name: "contact_index", table: "blocked_numbers", newName: "number_index");
            migrationBuilder.RenameIndex(name: "ix_blocked_contacts_account_id", table: "blocked_numbers", newName: "ix_blocked_numbers_account_id");
            migrationBuilder.Sql("alter table blocked_numbers rename constraint pk_blocked_contacts to pk_blocked_numbers;");
        }
    }
}
