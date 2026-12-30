using Microsoft.EntityFrameworkCore;
using Platform.Identity.Application.Checks;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;

namespace Platform.Identity.Infrastructure.Checks;

internal sealed class CheckStore(IdentityContext context) : ICheckStore
{
    public async Task<IReadOnlyList<WaitingAccount>> ListWaitingAsync(int most, CancellationToken cancellationToken)
    {
        var waiting = context.Papers.Where(paper => paper.State == PaperState.Waiting)
            .Select(paper => new { paper.AccountId, IsPaper = 1, Since = paper.GivenAt });
        var riders = (await context.RiderProfiles.Where(rider => rider.State == RiderState.Waiting)
                .Select(rider => new { rider.Id, rider.SentAt })
                .ToListAsync(cancellationToken))
            .ToDictionary(rider => rider.Id.Value, rider => rider.SentAt!.Value);
        var papers = await waiting.GroupBy(row => row.AccountId)
            .Select(group => new { group.Key, Papers = group.Count(), Since = group.Min(row => row.Since) })
            .ToDictionaryAsync(group => group.Key, cancellationToken);

        return
        [
            .. papers.Keys.Union(riders.Keys)
                .Select(account => new WaitingAccount(
                    account,
                    papers.TryGetValue(account, out var open) ? open.Papers : 0,
                    riders.TryGetValue(account, out var sentAt) ? sentAt : papers[account].Since))
                .OrderBy(row => row.Since).ThenBy(row => row.AccountId)
                .Take(most),
        ];
    }

    public async Task<IReadOnlyList<RiderProfile>> ListRidersAsync(
        IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken)
    {
        RiderProfileId[] ids = [.. accounts.Select(account => new RiderProfileId(account))];
        return await context.RiderProfiles.AsNoTracking().Where(rider => ids.Contains(rider.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RiderProfile>> ListRidersAsync(
        RiderFilter filter, int most, CancellationToken cancellationToken)
    {
        var riders = context.RiderProfiles.AsNoTracking();
        riders = filter.State is { } state ? riders.Where(rider => rider.State == state) : riders;
        riders = filter.PlateIndex is { } plate
            ? riders.Where(rider => context.Vehicles.Any(vehicle =>
                vehicle.AccountId == (Guid)(object)rider.Id && vehicle.PlateIndex == plate))
            : riders;

        if (filter.After is { } after)
        {
            var last = new RiderProfileId(after);
            var openedAt = context.RiderProfiles.Where(rider => rider.Id == last).Select(rider => rider.OpenedAt);
            riders = riders.Where(rider => openedAt.Any(at => rider.OpenedAt < at
                || (rider.OpenedAt == at && (Guid)(object)rider.Id > after)));
        }

        return await riders.OrderByDescending(rider => rider.OpenedAt).ThenBy(rider => rider.Id)
            .Take(most).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Vehicle>> ListVehiclesAsync(
        IReadOnlyCollection<Guid> accounts, CancellationToken cancellationToken) =>
        await context.Vehicles.AsNoTracking().Where(vehicle => accounts.Contains(vehicle.AccountId)).ToListAsync(cancellationToken);

    public Task<int> CountSameNumberAsync(Paper paper, CancellationToken cancellationToken) =>
        paper.NumberIndex is null
            ? Task.FromResult(0)
            : context.Papers
                .Where(other => other.Kind == paper.Kind && other.NumberIndex == paper.NumberIndex && other.AccountId != paper.AccountId)
                .Select(other => other.AccountId).Distinct().CountAsync(cancellationToken);

    public Task<int> CountSamePlateAsync(Vehicle vehicle, CancellationToken cancellationToken) =>
        context.Vehicles
            .Where(other => other.PlateIndex == vehicle.PlateIndex && other.AccountId != vehicle.AccountId)
            .Select(other => other.AccountId).Distinct().CountAsync(cancellationToken);
}
