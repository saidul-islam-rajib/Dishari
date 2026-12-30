using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Domain.Papers;

public enum StepState
{
    Missing,
    Given,
    Waiting,
    Refused,
    Ended,
    Accepted,
}

public sealed record PaperStep(string Paper, StepState State, DateOnly? NeededFrom, DateOnly? LastDay, bool HasNewer)
{
    public bool IsDone(DateOnly today) => State == StepState.Accepted || NeededFrom > today;

    public bool IsAnswered(DateOnly today) => IsDone(today) || State is StepState.Given or StepState.Waiting;
}

public sealed record Readiness(IReadOnlyList<PaperStep> Steps, DateOnly Today)
{
    public bool AreAllGiven => Steps.All(step => step.IsAnswered(Today));

    public bool AreAllGood => Steps.All(step => step.IsDone(Today));

    public DateOnly? GoodUntil => Steps
        .Where(step => step.State != StepState.Accepted || step.LastDay is not null)
        .Select(step => new[] { step.State == StepState.Accepted ? step.LastDay : null, step.NeededFrom?.AddDays(-1) }.Max())
        .Min();

    public static Readiness Of(
        VehicleNeeds needs, Vehicle vehicle, IReadOnlyCollection<Paper> papers, Func<string, PaperKind?> find, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(needs);
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(find);
        return new Readiness(
            [
                .. from need in needs.Papers
                   let kind = find(need.Paper)
                   where kind is not null && (kind.Only == PaperCase.Always || !vehicle.IsOwn)
                   select ToStep(need, [.. papers.Where(paper => paper.IsOf(kind.Key, OwnerOf(kind, vehicle)))], today),
            ],
            today);
    }

    public static VehicleId? OwnerOf(PaperKind kind, Vehicle? vehicle)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return kind.Of == PaperOwner.Vehicle ? vehicle?.Id : null;
    }

    private static PaperStep ToStep(PaperNeed need, IReadOnlyCollection<Paper> papers, DateOnly today)
    {
        var from = need.IsNeeded(today) ? null : need.From;
        var newest = papers.Where(paper => paper.State != PaperState.Replaced)
            .OrderBy(paper => paper.GivenAt).ThenBy(paper => paper.Id.Value).LastOrDefault();
        var accepted = papers.FirstOrDefault(paper => paper.State == PaperState.Accepted);

        return accepted?.IsGood(today) == true
            ? new PaperStep(need.Paper, StepState.Accepted, from, accepted.LastDay, newest != accepted)
            : new PaperStep(need.Paper, StateOf(newest), from, newest?.LastDay, HasNewer: false);
    }

    private static StepState StateOf(Paper? paper) => paper?.State switch
    {
        PaperState.Given => StepState.Given,
        PaperState.Waiting => StepState.Waiting,
        PaperState.Refused => StepState.Refused,
        PaperState.Accepted => StepState.Ended,
        _ => StepState.Missing,
    };
}
