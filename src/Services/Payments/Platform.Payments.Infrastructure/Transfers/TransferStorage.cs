using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Transfers;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Transfers;

public sealed class AskingOptions
{
    public const string Section = "Asking";

    [Required]
    public TimeSpan? LookEvery { get; set; }

    [Required]
    public TimeSpan? FirstPause { get; set; }

    [Required]
    public TimeSpan? LongestPause { get; set; }

    [Required]
    public TimeSpan? SoonestAgain { get; set; }

    [Required]
    public TimeSpan? GiveUpAfter { get; set; }
}

internal sealed class Pauses(AskingOptions options) : IPauses
{
    private const int MostDoublings = 20;

    public TimeSpan After(int tries) => TimeSpan.FromTicks(Math.Min(
        options.LongestPause!.Value.Ticks,
        options.FirstPause!.Value.Ticks * (1L << Math.Clamp(tries, 0, MostDoublings))));
}

internal sealed class AskingTimes(AskingOptions options) : IAskingTimes
{
    public TimeSpan SoonestAgain => options.SoonestAgain!.Value;

    public TimeSpan GiveUpAfter => options.GiveUpAfter!.Value;
}

internal sealed class TransferStore(PaymentsContext context) : ITransferStore
{
    public async Task<IReadOnlyList<TransferId>> ListDueAsync(
        DateTimeOffset now, int most, CancellationToken cancellationToken) =>
        await context.Transfers.Where(transfer => transfer.NextAt <= now)
            .OrderBy(transfer => transfer.NextAt).Select(transfer => transfer.Id).Take(most).ToListAsync(cancellationToken);

    public Task<Transfer?> FindAsync(TransferId id, CancellationToken cancellationToken) =>
        context.Transfers.SingleOrDefaultAsync(transfer => transfer.Id == id, cancellationToken);

    public void Add(Transfer transfer) => context.Transfers.Add(transfer);
}

public sealed class TransferWatch(
    IServiceScopeFactory scopes, AskingOptions options, TimeProvider clock, ILogger<TransferWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<TransferRound>().RunAsync(cancellationToken);
}

internal sealed class TransferMapping : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.Property(transfer => transfer.Kind).HasConversion<string>();
        builder.Property(transfer => transfer.State).HasConversion<string>();
        builder.Ignore(transfer => transfer.IsOver);
        builder.HasIndex(transfer => transfer.NextAt);
        builder.HasIndex(transfer => transfer.CompanyNumber).IsUnique();
        builder.HasIndex(transfer => new { transfer.Kind, transfer.SubjectId });
    }
}
