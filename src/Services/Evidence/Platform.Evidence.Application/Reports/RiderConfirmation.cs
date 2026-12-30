using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Domain;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Application.Reports;

public sealed class RiderConfirmation(
    IReportStore reports,
    IReviewStore reviews,
    ISenderStore senders,
    IDangerTypeCatalog types,
    ReportRules rules,
    SameHole holes,
    HoleProof proof,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task TryAsync(Report lead, Report added, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lead);
        ArgumentNullException.ThrowIfNull(added);
        var values = await settings.ReadAsync(cancellationToken);

        if (values.Switch(EvidenceSettings.ReviewOn))
        {
            return;
        }

        var joined = await reports.ListJoinedAsync(lead.Id, cancellationToken);
        Report[] all = [.. joined.Append(lead).Append(added).DistinctBy(report => report.Id)
            .Where(report => report is { Signs.Count: 0, Find: not { Alone: true } })];
        var support = Support.Of(all, TimeSpan.FromMinutes(values.WholeNumber(EvidenceSettings.TripMinutes)));

        if (support.Riders < values.WholeNumber(EvidenceSettings.RidersNeeded)
            && !await senders.TrustsAnyAsync([.. all.Select(report => report.ReporterId).OfType<Guid>()], cancellationToken))
        {
            return;
        }

        var hole = Describe(lead, all);

        if (!rules.Check(hole).Succeeded
            || lead.Confirm(new Judgement(ReviewKind.Approve, hole, null), identifiers.Next(), clock.GetUtcNow()) is not { } decision)
        {
            return;
        }

        reviews.Add(decision);
        added.Follow(lead);
        await holes.FollowAsync(lead, cancellationToken);
        await proof.PointAsync(lead.Id.Value, lead.Id.Value, cancellationToken);
        await proof.AddAsync(added, lead.Id.Value, cancellationToken);
    }

    private DangerDetails Describe(Report lead, IReadOnlyCollection<Report> all)
    {
        var isSized = types.All.Single(type => type.Key == lead.Sighting.Type).Sized;
        return new DangerDetails
        {
            Type = lead.Sighting.Type,
            Place = Support.FindMiddle(all),
            Direction = lead.Sighting.Direction,
            Height = lead.Sighting.Height,
            Size = isSized ? new DangerSize(null, null, null, SharpEdge: false) : null,
            ChosenLevel = isSized ? DangerLevel.Serious : null,
            Source = DangerSource.Rider,
        };
    }
}
