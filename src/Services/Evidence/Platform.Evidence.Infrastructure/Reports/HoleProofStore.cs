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
        var lead = new ReportId(holeId);
        var reports = await context.Reports.AsNoTracking()
            .Where(report => report.Id == lead || report.LeadId == lead)
            .ToListAsync(cancellationToken);
        var owners = reports
            .SelectMany(report => report.Files, (report, file) => (File: UploadId.From(file), report.ReporterId))
            .ToDictionary(pair => pair.File, pair => pair.ReporterId);
        UploadId[] sent = [.. owners.Keys];
        var files = await context.Uploads
            .Where(upload => upload.ProvesHoleId == holeId || sent.Contains(upload.Id))
            .ToListAsync(cancellationToken);
        return [.. files.Where(file => file.ProvesHoleId == holeId || owners[file.Id] == file.OwnerId)];
    }

    public async Task<IReadOnlyList<Upload>> ListFilesOfAsync(Report report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        UploadId[] sent = [.. report.Files.Select(UploadId.From)];
        return await context.Uploads
            .Where(upload => sent.Contains(upload.Id) && upload.OwnerId == report.ReporterId)
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid?> FindHoleOfAsync(Upload file, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        var report = await context.Reports.AsNoTracking().SingleOrDefaultAsync(
            report => report.Files.Contains(file.Id.Value)
                && report.ReporterId == file.OwnerId
                && report.State == ReportState.Approved,
            cancellationToken);

        if (report is null)
        {
            return null;
        }

        var hole = (report.LeadId ?? report.Id).Value;
        return await IsGoneAsync(hole, cancellationToken) ? null : hole;
    }

    public Task<bool> IsGoneAsync(Guid holeId, CancellationToken cancellationToken) =>
        context.KnownHoles.AnyAsync(known => known.HoleId == holeId && known.Gone, cancellationToken);

    public async Task<bool> LearnAsync(Guid holeId, int version, bool active, CancellationToken cancellationToken)
    {
        if (await context.KnownHoles.FindAsync([holeId], cancellationToken) is not { } hole)
        {
            hole = new KnownHole(holeId);
            context.KnownHoles.Add(hole);
        }

        return hole.Learn(version, active);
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
