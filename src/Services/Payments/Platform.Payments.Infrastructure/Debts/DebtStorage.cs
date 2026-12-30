using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Payments.Application.Debts;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Debts;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Payments.Infrastructure.Debts;

public sealed class DebtOptions
{
    public const string Section = "Debts";

    [Required]
    public TimeSpan? LookEvery { get; set; }

    [Required]
    public TimeSpan? PayWithin { get; set; }
}

internal sealed class DebtTimes(DebtOptions options) : IDebtTimes
{
    public TimeSpan PayWithin => options.PayWithin!.Value;
}

internal sealed class DebtStore(PaymentsContext context) : IDebtStore
{
    public Task<DebtStand?> FindAsync(Guid earnerId, CancellationToken cancellationToken) =>
        context.DebtStands.SingleOrDefaultAsync(stand => stand.Id == new DebtStandId(earnerId), cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListOutdatedAsync(long limit, int most, CancellationToken cancellationToken)
    {
        var owed = context.BookingLines.Where(line => line.Purpose == Purpose.OwedByPerson)
            .GroupBy(line => line.Owner!.Value)
            .Select(lines => new { Earner = lines.Key, Paisa = lines.Sum(line => line.Paisa) });
        var over = await owed.Where(debt => debt.Paisa > 0 && debt.Paisa >= limit).Select(debt => debt.Earner)
            .ToListAsync(cancellationToken);
        var marked = await context.DebtStands.Where(stand => stand.IsOver).Select(stand => stand.Id).ToListAsync(cancellationToken);
        return [.. over.ToHashSet().Except(marked.Select(id => id.Value))
            .Union(marked.Select(id => id.Value).Except(over)).Take(most)];
    }

    public void Add(DebtStand stand) => context.DebtStands.Add(stand);
}

public sealed class DebtWatch(IServiceScopeFactory scopes, DebtOptions options, TimeProvider clock, ILogger<DebtWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<DebtRound>().RunAsync(cancellationToken);
}
