using Platform.Domain;

namespace Platform.Evidence.Domain.Misuse;

public sealed record StepOrder(IReadOnlyList<StepKind> Kinds)
{
    public static StepOrder Parse(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return new StepOrder(
            [.. names
                .Where(Enum.GetNames<StepKind>().Contains)
                .Select(Enum.Parse<StepKind>)
                .Distinct()]);
    }

    public StepKind? FindNext(IEnumerable<MisuseStep> remembered)
    {
        var reached = remembered
            .Where(step => step.LiftedAt is null)
            .Select(step => IndexOf(step.Kind))
            .DefaultIfEmpty(-1)
            .Max();
        return Kinds.Count == 0 ? null : Kinds[Math.Min(reached + 1, Kinds.Count - 1)];
    }

    public Result<Unit> Check(StepKind kind, bool isVerySerious, IReadOnlyCollection<MisuseStep> remembered)
    {
        if (IndexOf(kind) < 0)
        {
            return new Error(MisuseErrorCodes.NotUsed, ErrorKind.Conflict, "kind");
        }

        return isVerySerious || IndexOf(kind) <= IndexOf(FindNext(remembered)!.Value)
            ? Unit.Value
            : new Error(MisuseErrorCodes.TooSoon, ErrorKind.Conflict, "kind");
    }

    private int IndexOf(StepKind kind) => Kinds.ToList().IndexOf(kind);
}
