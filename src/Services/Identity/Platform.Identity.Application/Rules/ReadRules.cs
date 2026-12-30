using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Rules;

public sealed record PaperRules(IReadOnlyList<PaperKind> Papers, IReadOnlyList<CurrentNeeds> Vehicles);

public sealed record ReadPaperRules : IQuery<PaperRules>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewRules);
}

public sealed class ReadPaperRulesHandler(IPaperCatalog catalog, VehicleNeedsReader needs)
    : IRequestHandler<ReadPaperRules, PaperRules>
{
    public async Task<Result<PaperRules>> HandleAsync(ReadPaperRules request, CancellationToken cancellationToken) =>
        new PaperRules(catalog.Papers, await needs.ListAsync(cancellationToken));
}

public sealed record JoinInfo(
    IReadOnlyList<string> Cities,
    string Proof,
    IReadOnlyList<PaperKind> Papers,
    IReadOnlyList<VehicleNeeds> Vehicles,
    IReadOnlyList<RefusalReason> Refusals,
    IReadOnlyList<WorkPhotoRefusal> WorkPhotoRefusals);

public sealed record ReadJoinInfo : IQuery<JoinInfo>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadJoinInfoHandler(IPaperCatalog catalog, VehicleNeedsReader needs, ISettings settings)
    : IRequestHandler<ReadJoinInfo, JoinInfo>
{
    public async Task<Result<JoinInfo>> HandleAsync(ReadJoinInfo request, CancellationToken cancellationToken) =>
        new JoinInfo(
            (await settings.ReadAsync(cancellationToken)).List(IdentitySettings.Cities),
            catalog.Proof.Key,
            catalog.Papers,
            [.. (await needs.ListAsync(cancellationToken)).Select(current => current.Needs).Where(vehicle => vehicle.IsOffered)],
            catalog.Refusals,
            catalog.WorkPhotoRefusals);
}
