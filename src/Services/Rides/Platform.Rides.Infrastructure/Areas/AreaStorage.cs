using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Application;
using Platform.Identity.Contracts.Events;
using Platform.Persistence;
using Platform.Rides.Application.Areas;
using Platform.Rides.Domain.Areas;
using Platform.Rides.Infrastructure.Persistence;

namespace Platform.Rides.Infrastructure.Areas;

public sealed class AreaStore(RidesContext context) : IAreaStore
{
    public async Task<IReadOnlyList<RideArea>> ListAsync(CancellationToken cancellationToken) =>
        await context.RideAreas.AsNoTracking().OrderBy(area => area.Name).ThenBy(area => area.Id).ToListAsync(cancellationToken);

    public Task<RideArea?> FindAsync(RideAreaId id, CancellationToken cancellationToken) =>
        context.RideAreas.SingleOrDefaultAsync(area => area.Id == id, cancellationToken);

    public Task<KnownLicence?> FindLicenceAsync(string service, CancellationToken cancellationToken) =>
        context.KnownLicences.SingleOrDefaultAsync(licence => licence.Service == service, cancellationToken);

    public void Add(RideArea area) => context.RideAreas.Add(area);

    public void Add(KnownLicence licence) => context.KnownLicences.Add(licence);
}

internal sealed class RideKindFile : IRideKinds
{
    private const string Resource = "ride-kinds.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public IReadOnlyList<RideKind> All { get; } = Read();

    private static RideKind[] Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<RideKind[]>(stream, _format)!;
    }
}

public sealed class LicenceConsumer(LicenceNews news) : IEventConsumer<ServiceLicenceChanged>
{
    public Task HandleAsync(ServiceLicenceChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var (service, isOpen, goodUntil, version) = integrationEvent;
        return news.LearnAsync(service, isOpen, goodUntil, version, cancellationToken);
    }
}

internal sealed class RideAreaMapping : IEntityTypeConfiguration<RideArea>
{
    public void Configure(EntityTypeBuilder<RideArea> builder)
    {
        builder.Property(area => area.Corners).HasJson();
        builder.Property(area => area.Kinds).HasJson();
        builder.Property(area => area.Hours).HasJson();
        builder.Property(area => area.Pause!).HasJson().IsRequired(false);
        builder.Property(area => area.Version).IsConcurrencyToken();
    }
}

internal sealed class KnownLicenceMapping : IEntityTypeConfiguration<KnownLicence>
{
    public void Configure(EntityTypeBuilder<KnownLicence> builder)
    {
        builder.HasIndex(licence => licence.Service).IsUnique();
        builder.Property(licence => licence.Version).IsConcurrencyToken();
    }
}
