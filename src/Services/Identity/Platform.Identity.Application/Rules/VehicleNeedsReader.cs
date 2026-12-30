using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Rules;

public sealed record CurrentNeeds(VehicleNeeds Needs, int Version);

public sealed class VehicleNeedsReader(IPaperCatalog catalog, IRuleStore rules)
{
    public async Task<IReadOnlyList<CurrentNeeds>> ListAsync(CancellationToken cancellationToken)
    {
        var changed = (await rules.ListAsync(cancellationToken)).ToDictionary(rule => rule.Vehicle);
        return
        [
            .. catalog.Vehicles.Select(vehicle => changed.TryGetValue(vehicle.Vehicle, out var rule)
                ? new CurrentNeeds(rule.ToNeeds(), rule.Version)
                : new CurrentNeeds(vehicle, 0)),
        ];
    }

    public async Task<VehicleNeeds?> FindAsync(string? vehicle, CancellationToken cancellationToken) =>
        (await ListAsync(cancellationToken)).FirstOrDefault(current => current.Needs.Vehicle == vehicle)?.Needs;
}
