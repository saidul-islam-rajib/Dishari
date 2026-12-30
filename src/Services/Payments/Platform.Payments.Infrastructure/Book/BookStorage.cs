using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Payments.Application.Book;
using Platform.Payments.Domain.Book;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Book;

internal sealed class BookStore(PaymentsContext context) : IBookStore
{
    public async Task<bool> HasAsync(Subject subject, BookingKind kind, CancellationToken cancellationToken) =>
        context.Bookings.Local.Any(booking => booking.Subject == subject && booking.Kind == kind)
        || await context.Bookings.AnyAsync(
            booking => booking.SubjectKind == subject.Kind && booking.SubjectId == subject.Id && booking.Kind == kind,
            cancellationToken);

    public async Task<long> SumAsync(Pot pot, CancellationToken cancellationToken)
    {
        var saved = await context.BookingLines
            .Where(line => line.Purpose == pot.Purpose && line.Owner == pot.Owner)
            .SumAsync(line => line.Paisa, cancellationToken);
        return saved + context.ChangeTracker.Entries<BookingLine>()
            .Where(entry => entry.State == EntityState.Added && entry.Entity.Pot == pot)
            .Sum(entry => entry.Entity.Paisa);
    }

    public Task LockAsync(Guid owner, CancellationToken cancellationToken) => context.LockAsync(owner, cancellationToken);

    public void Add(Booking booking) => context.Bookings.Add(booking);
}

internal sealed class BookingMapping : IEntityTypeConfiguration<Booking>
{
    private const string BookingId = "BookingId";

    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.Property(booking => booking.Kind).HasConversion<string>();
        builder.Ignore(booking => booking.Subject);
        builder.HasIndex(booking => new { booking.SubjectKind, booking.SubjectId, booking.Kind }).IsUnique();
        builder.HasIndex(booking => booking.BookedAt);
        builder.HasMany(booking => booking.Lines).WithOne().HasForeignKey(BookingId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(booking => booking.Lines).AutoInclude();
    }
}

internal sealed class BookingLineMapping : IEntityTypeConfiguration<BookingLine>
{
    public void Configure(EntityTypeBuilder<BookingLine> builder)
    {
        builder.Property<BookingId>("BookingId");
        builder.HasKey("BookingId", nameof(BookingLine.Number));
        builder.Property(line => line.Number).ValueGeneratedNever();
        builder.Property(line => line.Purpose).HasConversion<string>();
        builder.Ignore(line => line.Pot);
        builder.HasIndex(line => new { line.Purpose, line.Owner }).IncludeProperties(line => line.Paisa);
    }
}
