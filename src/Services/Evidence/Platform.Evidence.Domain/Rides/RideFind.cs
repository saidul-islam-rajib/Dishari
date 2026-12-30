using Platform.Evidence.Domain.Reports;

namespace Platform.Evidence.Domain.Rides;

public sealed record RideFind(
    Guid Id,
    Guid VideoId,
    string Type,
    ModelFind Found,
    TrackPoint Point,
    IReadOnlyList<RidePicture> Pictures);
