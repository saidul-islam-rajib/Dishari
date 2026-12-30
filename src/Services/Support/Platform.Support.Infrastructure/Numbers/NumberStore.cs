using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Support.Application.Numbers;
using Platform.Support.Domain.Numbers;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Numbers;

internal sealed class NumberStore(SupportContext context) : INumberStore
{
    public async Task<IReadOnlyList<CheckedNumber>> ListAsync(CancellationToken cancellationToken) =>
        await context.CheckedNumbers.AsNoTracking()
            .OrderBy(number => number.Place).ThenBy(number => number.Office).ThenBy(number => number.Id)
            .ToListAsync(cancellationToken);

    public Task<CheckedNumber?> FindAsync(CheckedNumberId id, CancellationToken cancellationToken) =>
        context.CheckedNumbers.SingleOrDefaultAsync(number => number.Id == id, cancellationToken);

    public Task<bool> IsKnownAsync(CheckedNumberId except, NumberKind kind, string number, CancellationToken cancellationToken) =>
        context.CheckedNumbers.AnyAsync(
            known => known.Id != except && known.Kind == kind && known.Number == number, cancellationToken);

    public void Add(CheckedNumber number) => context.CheckedNumbers.Add(number);

    public void Remove(CheckedNumber number) => context.CheckedNumbers.Remove(number);
}

internal sealed class CheckedNumberMapping : IEntityTypeConfiguration<CheckedNumber>
{
    public void Configure(EntityTypeBuilder<CheckedNumber> builder)
    {
        builder.Property(number => number.Kind).HasConversion<string>();
        builder.ComplexProperty(number => number.Hours);
        builder.HasIndex(number => new { number.Kind, number.Number }).IsUnique();
    }
}
