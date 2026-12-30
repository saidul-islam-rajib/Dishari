using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Payments.Application.Bank;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Infrastructure.Persistence;

namespace Platform.Payments.Infrastructure.Bank;

internal sealed class BankRuleFile : IBankRules
{
    private const string Resource = "bank-list.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web);

    public BankRuleFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        (ReferencePrefix, Formats) = JsonSerializer.Deserialize<Content>(stream, _format)!;
    }

    public string ReferencePrefix { get; }

    public IReadOnlyList<BankFormat> Formats { get; }

    private sealed record Content(string ReferencePrefix, IReadOnlyList<BankFormat> Formats);
}

internal sealed class BankLineStore(PaymentsContext context) : IBankLineStore
{
    private static readonly Guid _lock = new("b1f1d5a4-0a35-4a0a-8a52-6b7f8b1f3c02");

    public Task<BankLine?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.BankLines.SingleOrDefaultAsync(line => line.Id == new BankLineId(id), cancellationToken);

    public async Task<IReadOnlyDictionary<string, BankLine>> ListKnownAsync(
        IReadOnlyCollection<string> numbers, CancellationToken cancellationToken) =>
        await context.BankLines.AsNoTracking().Where(line => numbers.Contains(line.BankNumber))
            .ToDictionaryAsync(line => line.BankNumber, cancellationToken);

    public async Task<IReadOnlyList<BankLine>> ListAsync(
        BankLineFilter filter, int size, CancellationToken cancellationToken)
    {
        var lines = context.BankLines.AsNoTracking();

        if (filter.State is { } state)
        {
            lines = lines.Where(line => line.State == state);
        }

        if (filter.After is { } after && await FindAsync(after, cancellationToken) is { } last)
        {
            lines = lines.Where(line => line.Day < last.Day
                || (line.Day == last.Day && line.BankNumber.CompareTo(last.BankNumber) > 0));
        }

        return await lines.OrderByDescending(line => line.Day).ThenBy(line => line.BankNumber).Take(size)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasNoteAsync(string note, CancellationToken cancellationToken) =>
        context.BankLines.AnyAsync(line => line.Note == note, cancellationToken);

    public Task LockAsync(CancellationToken cancellationToken) => context.LockAsync(_lock, cancellationToken);

    public void Add(BankLine line) => context.BankLines.Add(line);
}

internal sealed class BankLineMapping : IEntityTypeConfiguration<BankLine>
{
    public void Configure(EntityTypeBuilder<BankLine> builder)
    {
        builder.Property(line => line.State).HasConversion<string>();
        builder.Property(line => line.BankNumber).HasMaxLength(BankListReader.LongestNumber);
        builder.Property(line => line.Text).HasMaxLength(BankListReader.LongestText);
        builder.HasIndex(line => line.BankNumber).IsUnique();
        builder.HasIndex(line => line.Note).IsUnique();
        builder.HasIndex(line => new { line.State, line.Day });
    }
}
