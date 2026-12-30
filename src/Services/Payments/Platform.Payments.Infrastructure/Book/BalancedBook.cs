using Microsoft.EntityFrameworkCore.Migrations;

namespace Platform.Payments.Infrastructure.Book;

internal static class BalancedBook
{
    public static void KeepBalanced(this MigrationBuilder migration) => migration.Sql(
        """
        create function check_booking() returns trigger language plpgsql as
        $body$
        declare
            checked uuid := coalesce(to_jsonb(new) ->> 'booking_id', to_jsonb(new) ->> 'id');
        begin
            if (select count(*) < 2 or sum(paisa) <> 0 from booking_lines where booking_id = checked) then
                raise exception 'booking % does not add up', checked using errcode = 'check_violation';
            end if;
            return null;
        end
        $body$;
        create constraint trigger check_booking after insert on bookings
        deferrable initially deferred for each row execute function check_booking();
        create constraint trigger check_booking after insert on booking_lines
        deferrable initially deferred for each row execute function check_booking();
        """);

    public static void StopBalancing(this MigrationBuilder migration) => migration.Sql(
        """
        drop trigger check_booking on booking_lines;
        drop trigger check_booking on bookings;
        drop function check_booking();
        """);
}
