namespace Platform.Live.Domain.Dangers;

public static class Compass
{
    public const int FullCircle = 360;
    public const int QuarterCircle = FullCircle / 4;

    public static int Difference(int first, int second)
    {
        var turn = Math.Abs(first - second) % FullCircle;
        return Math.Min(turn, FullCircle - turn);
    }
}
