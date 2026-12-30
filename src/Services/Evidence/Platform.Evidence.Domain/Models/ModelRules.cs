namespace Platform.Evidence.Domain.Models;

public sealed record ModelFault(string Code, string? Condition = null);

public static class ModelRules
{
    public static IReadOnlyList<ModelFault> Compare(ModelFacts next, ModelFacts? live)
    {
        ArgumentNullException.ThrowIfNull(next);

        if (next.Scores.Total is null || next.Scores.All.Found is null)
        {
            return [new ModelFault(ModelErrorCodes.NotScored)];
        }

        if (live is null)
        {
            return [];
        }

        return FindScores(next, live) is { } scores
            ? [.. FindFaults(next.Scores, scores)]
            : [new ModelFault(ModelErrorCodes.NotCompared)];
    }

    private static ModelScores? FindScores(ModelFacts next, ModelFacts live) =>
        next.Against?.Sha256 == live.Network.Sha256 ? next.Against.Scores
        : next.Set.Number == live.Set.Number ? live.Scores
        : null;

    private static IEnumerable<ModelFault> FindFaults(ModelScores next, ModelScores live)
    {
        if (next.All.Found!.Value < (live.All.Found?.Value ?? 0))
        {
            yield return new ModelFault(ModelErrorCodes.MissesMore);
        }

        if (next.Total!.Value < (live.Total?.Value ?? 0))
        {
            yield return new ModelFault(ModelErrorCodes.LowerScore);
        }

        if (IsClearlyWorse(next.All.Right, live.All.Right))
        {
            yield return new ModelFault(ModelErrorCodes.MoreFalse);
        }

        foreach (var condition in live.Conditions.Where(condition => condition.Enough))
        {
            if (IsClearlyWorse(next.Conditions.FirstOrDefault(other => other.Name == condition.Name)?.Found, condition.Found))
            {
                yield return new ModelFault(ModelErrorCodes.WorseCondition, condition.Name);
            }
        }
    }

    private static bool IsClearlyWorse(ModelShare? next, ModelShare? live) => live is not null && (next?.Value ?? 0) < live.Lowest;
}
