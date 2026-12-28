using Microsoft.EntityFrameworkCore.Migrations;

namespace Platform.Persistence;

public static class ProtectedTable
{
    public static void RefuseEditing(this MigrationBuilder migration, string table)
    {
        ArgumentNullException.ThrowIfNull(migration);
        migration.Sql(
            $"""
            create function refuse_editing_{table}() returns trigger language plpgsql as
            $body$ begin raise exception '{table} can only grow' using errcode = 'insufficient_privilege'; end $body$;
            create trigger refuse_editing_{table} before update or delete or truncate on {table}
            for each statement execute function refuse_editing_{table}();
            """);
    }

    public static void AllowEditing(this MigrationBuilder migration, string table)
    {
        ArgumentNullException.ThrowIfNull(migration);
        migration.Sql($"drop trigger refuse_editing_{table} on {table}; drop function refuse_editing_{table}();");
    }
}
