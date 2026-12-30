using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Payments.Domain;
using Platform.Payments.Domain.Book;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Payments.Infrastructure.Persistence;

public sealed class PaymentsContext(DbContextOptions<PaymentsContext> options)
    : ServiceContext(options, PaymentsDomain.Assembly, typeof(PaymentsContext).Assembly)
{
    internal DbSet<Booking> Bookings => Set<Booking>();

    internal DbSet<BookingLine> BookingLines => Set<BookingLine>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
