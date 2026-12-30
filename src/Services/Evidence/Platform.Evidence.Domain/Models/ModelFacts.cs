namespace Platform.Evidence.Domain.Models;

public sealed record ModelNetwork(string File, string Sha256, long Bytes);

public sealed record ModelInput(int Side, IReadOnlyList<double> Mean, IReadOnlyList<double> Deviation);

public sealed record ModelSet(int Number, string Sha256, IReadOnlyList<string> Missing);

public sealed record ModelAverage(double Value, double Lowest, double Highest);

public sealed record ModelShare(int Right, int Total, double Value, double Lowest, double Highest);

public record ModelScore(int Pictures, ModelShare? Found, ModelShare? Right, bool Enough);

public sealed record NamedScore(string Name, int Pictures, ModelShare? Found, ModelShare? Right, bool Enough)
    : ModelScore(Pictures, Found, Right, Enough);

public sealed record ModelMistake(string Name, int Times);

public sealed record ModelScores(
    double Level,
    ModelAverage? Total,
    ModelScore All,
    IReadOnlyList<NamedScore> Types,
    IReadOnlyList<NamedScore> Conditions,
    IReadOnlyList<ModelMistake> Mistaken);

public sealed record OtherModel(string Name, double Seconds, ModelAverage? Total, ModelShare? Found, ModelShare? Right);

public sealed record ModelComparison(string Reason, bool Sure, IReadOnlyList<OtherModel> Others);

public sealed record ModelAgainst(string Sha256, ModelScores Scores);

public sealed record ModelFacts(
    string Name,
    DateTimeOffset MadeAt,
    ModelNetwork Network,
    string Licence,
    string Source,
    string Weights,
    ModelInput Input,
    IReadOnlyList<string> Dangers,
    IReadOnlyList<string> Lookalikes,
    ModelSet Set,
    double Seconds,
    ModelScores Scores,
    ModelComparison Comparison,
    ModelAgainst? Against = null)
{
    private const int Colours = 3;

    public bool IsWhole =>
        Name.Length > 0
        && Dangers.Count > 0
        && Input is { Side: > 0, Mean.Count: Colours, Deviation.Count: Colours }
        && Input.Deviation.All(deviation => deviation > 0)
        && IsShare(Scores.Level)
        && (Scores.Total is null || IsShare(Scores.Total.Value))
        && Seconds >= 0;

    private static bool IsShare(double value) => value is >= 0 and <= 1;
}
