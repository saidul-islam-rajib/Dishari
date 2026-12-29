namespace Platform.Live.Domain.Roads;

public sealed record KeptLane(int Lanes, int Lane)
{
    public bool IsOnRoad(int mostLanes) => Lanes >= 1 && Lanes <= mostLanes && Lane >= 1 && Lane <= Lanes;

    public double ShareToMiddle => ((Lanes + 1) / 2.0) - Lane;
}

public sealed record RoadLanes(int Count, double Metres, int Rides);
