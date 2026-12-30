using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Application.Rules;

public interface IPaperCatalog
{
    IReadOnlyList<PaperKind> Papers { get; }

    IReadOnlyList<VehicleNeeds> Vehicles { get; }

    IReadOnlyList<RefusalReason> Refusals { get; }

    PaperKind Proof { get; }

    PaperKind Face { get; }

    IReadOnlyList<WorkPhotoRefusal> WorkPhotoRefusals { get; }

    PaperKind? Find(string? key);

    bool NeedsHelmet(string? vehicle);

    string FirstNameOf(string name);
}

public interface IRuleStore
{
    Task<IReadOnlyList<VehicleRule>> ListAsync(CancellationToken cancellationToken);

    Task<VehicleRule?> FindAsync(string vehicle, CancellationToken cancellationToken);

    void Add(VehicleRule rule);
}
