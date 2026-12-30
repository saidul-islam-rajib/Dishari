using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.Riders;

public sealed class StandingOptions
{
    public const string Section = "Standing";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class StandingWatch(
    IServiceScopeFactory scopes, StandingOptions options, TimeProvider clock, ILogger<StandingWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<StandingRound>().WatchAsync(cancellationToken);
}

internal sealed class StandingAnnouncer(IdentityContext context, Standings standings) : IBeforeCommit
{
    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        Guid[] touched =
        [
            .. context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => entry.Entity switch
                {
                    Person person => person.AccountId,
                    RiderProfile rider => rider.AccountId,
                    Vehicle vehicle => vehicle.AccountId,
                    Paper paper => paper.AccountId,
                    WorkPhoto photo => photo.AccountId,
                    _ => (Guid?)null,
                })
                .OfType<Guid>().Distinct().Order(),
        ];

        if (touched.Length == 0)
        {
            return;
        }

        await context.SaveChangesAsync(cancellationToken);

        foreach (var account in touched)
        {
            await standings.RefreshAsync(account, cancellationToken);
        }
    }
}
