using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Live.Contracts.Events;

namespace Platform.Evidence.Infrastructure.Reports;

internal sealed class HoleProofStore(EvidenceContext context) : IHoleProofStore
{
    public async Task<IReadOnlyList<Upload>> ListFilesAsync(Guid holeId, CancellationToken cancellationToken)
    {
        var report = await context.Reports.AsNoTracking()
            .SingleOrDefaultAsync(report => report.Id == new ReportId(holeId), cancellationToken);
        UploadId[] own = [.. (report?.Files ?? []).Select(UploadId.From)];
        var owner = report?.ReporterId;
        return await context.Uploads
            .Where(upload => upload.ProvesHoleId == holeId || (own.Contains(upload.Id) && upload.OwnerId == owner))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> LearnAsync(Guid holeId, int version, CancellationToken cancellationToken)
    {
        if (await context.KnownHoles.FindAsync([holeId], cancellationToken) is not { } hole)
        {
            hole = new KnownHole(holeId);
            context.KnownHoles.Add(hole);
        }

        return hole.Learn(version);
    }
}

public sealed class HoleStateConsumer(IServiceScopeFactory scopes) : IEventConsumer<HoleStateChanged>
{
    public async Task HandleAsync(HoleStateChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync<Unit>(
            async token =>
            {
                await scope.ServiceProvider.GetRequiredService<HoleProof>().FollowAsync(
                    integrationEvent.HoleId,
                    integrationEvent.Version,
                    integrationEvent.Active,
                    integrationEvent.MergedInto,
                    token);
                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"The state of hole {integrationEvent.HoleId} changed meanwhile.");
        }
    }
}

internal sealed class KnownHoleMapping : IEntityTypeConfiguration<KnownHole>
{
    public void Configure(EntityTypeBuilder<KnownHole> builder)
    {
        builder.HasKey(hole => hole.HoleId);
        builder.Property(hole => hole.HoleId).ValueGeneratedNever();
        builder.Property(hole => hole.Version).IsConcurrencyToken();
    }
}
