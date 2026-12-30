namespace Platform.Live.Domain.Rides;

public sealed record SpeedSums
{
    public static SpeedSums None { get; } = new();

    public int Passes { get; init; }

    public double Speed { get; init; }

    public double Drop { get; init; }

    public double DropSquares { get; init; }

    public double? MeanSpeed() => Passes == 0 ? null : Speed / Passes;

    public double? MeanDrop() => Passes == 0 ? null : Drop / Passes;

    public double ErrorSquare() =>
        Passes < 2 ? double.PositiveInfinity : Math.Max(0, DropSquares - (Drop * Drop / Passes)) / (Passes - 1) / Passes;

    public static SpeedSums operator +(SpeedSums left, SpeedSums right) => Add(left, right);

    public static SpeedSums Add(SpeedSums left, SpeedSums right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new SpeedSums
        {
            Passes = left.Passes + right.Passes,
            Speed = left.Speed + right.Speed,
            Drop = left.Drop + right.Drop,
            DropSquares = left.DropSquares + right.DropSquares,
        };
    }

    public bool IsPossible(int mostPasses, double mostKmh) =>
        Passes >= 0
        && Passes <= mostPasses
        && Speed >= 0
        && Speed <= Passes * mostKmh
        && Math.Abs(Drop) <= Passes * mostKmh
        && DropSquares >= 0
        && DropSquares <= Passes * mostKmh * mostKmh;
}

public sealed record PassSpeeds
{
    public SpeedSums Warned { get; init; } = SpeedSums.None;

    public SpeedSums Late { get; init; } = SpeedSums.None;

    public SpeedSums Silent { get; init; } = SpeedSums.None;
}

public enum SpeedEffect
{
    TooEarly,
    Slower,
    NoDifference,
    Faster,
}

public sealed record SpeedComparison(SpeedEffect Effect, double? Difference, double? Margin)
{
    private const double ErrorsInNinetyFivePercent = 1.96;

    public static SpeedComparison Of(SpeedSums warned, SpeedSums silent, int leastPasses)
    {
        ArgumentNullException.ThrowIfNull(warned);
        ArgumentNullException.ThrowIfNull(silent);

        if (Math.Min(warned.Passes, silent.Passes) < Math.Max(leastPasses, 2))
        {
            return new SpeedComparison(SpeedEffect.TooEarly, null, null);
        }

        var difference = (warned.MeanDrop() - silent.MeanDrop())!.Value;
        var margin = ErrorsInNinetyFivePercent * Math.Sqrt(warned.ErrorSquare() + silent.ErrorSquare());
        var effect = Math.Abs(difference) <= margin ? SpeedEffect.NoDifference
            : difference > 0 ? SpeedEffect.Slower
            : SpeedEffect.Faster;
        return new SpeedComparison(effect, difference, margin);
    }
}
