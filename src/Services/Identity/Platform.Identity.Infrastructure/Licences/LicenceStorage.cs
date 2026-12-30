using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Identity.Application.Licences;
using Platform.Identity.Domain.Licences;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Identity.Infrastructure.Riders;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.Licences;

internal sealed class ServiceFile : IServiceList
{
    private const string Resource = "services.json";

    public IReadOnlyList<KnownService> All { get; } = Read();

    private static KnownService[] Read()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        return JsonSerializer.Deserialize<KnownService[]>(stream, JsonSerializerOptions.Web)!;
    }
}

internal sealed class LicenceStore(IdentityContext context) : ILicenceStore
{
    public async Task<IReadOnlyList<CompanyService>> ListAsync(CancellationToken cancellationToken) =>
        await context.CompanyServices.AsNoTracking().ToListAsync(cancellationToken);

    public Task<CompanyService?> FindAsync(string service, CancellationToken cancellationToken) =>
        context.CompanyServices.SingleOrDefaultAsync(known => known.Service == service, cancellationToken);

    public async Task<IReadOnlyList<string>> ListEndedAsync(DateOnly today, CancellationToken cancellationToken) =>
        await context.CompanyServices.Where(service => service.IsOn && service.LastDay < today)
            .Select(service => service.Service).ToListAsync(cancellationToken);

    public void Add(CompanyService service) => context.CompanyServices.Add(service);
}

public sealed class LicenceWatch(
    IServiceScopeFactory scopes, StandingOptions options, TimeProvider clock, ILogger<LicenceWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<LicenceRound>().WatchAsync(cancellationToken);
}

internal sealed class CompanyServiceMapping : IEntityTypeConfiguration<CompanyService>
{
    public void Configure(EntityTypeBuilder<CompanyService> builder)
    {
        builder.HasIndex(service => service.Service).IsUnique();
        builder.Property(service => service.Licence).HasJson();
        builder.Property(service => service.Version).IsConcurrencyToken();
        builder.Ignore(service => service.HasLicence);
    }
}
