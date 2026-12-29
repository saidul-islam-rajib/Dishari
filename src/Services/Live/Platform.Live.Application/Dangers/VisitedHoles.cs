using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record HoleVisit(
    Guid Id, Guid HoleId, bool Repaired, Place Place, double AccuracyMetres, DateTimeOffset SeenAt, Guid By);

public sealed class VisitedHoles(IDangerStore dangers, DangerWork work, ISettings settings, TimeProvider clock)
{
    public async Task<Result<Unit>> KeepAsync(HoleVisit visit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visit);
        var metres = (await settings.ReadAsync(cancellationToken)).WholeNumber(LiveSettings.VisitMetres);

        if (await FindAsync(visit.HoleId, cancellationToken) is not { } danger
            || visit.AccuracyMetres > metres
            || danger.Facts.Details.Place.MetresTo(visit.Place) > metres)
        {
            return Unit.Value;
        }

        var type = await work.TypeOfAsync(danger, cancellationToken);

        if (!type.Succeeded)
        {
            return Result.Failure<Unit>(type.Errors);
        }

        danger.Visit(visit.Repaired, type.Value.State, visit.SeenAt, new DangerStamp(visit.Id, clock.GetUtcNow(), visit.By, null));
        return Unit.Value;
    }

    private async Task<Danger?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var danger = await dangers.FindAsync(new DangerId(id), cancellationToken);

        while (danger?.Facts.MergedInto is { } target)
        {
            danger = await dangers.FindAsync(new DangerId(target), cancellationToken);
        }

        return danger;
    }
}
