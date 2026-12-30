using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Domain.Areas;

public sealed record RideKindText(string Name, string Help);

public sealed record RideKind(
    string Key,
    IReadOnlyList<string> Vehicles,
    int Seats,
    bool TakesLuggage,
    RoadUser User,
    IReadOnlyDictionary<string, RideKindText> Texts);
