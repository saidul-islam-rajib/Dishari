using Platform.Dangers;

namespace Platform.Tracking.Application.Places;

public sealed record PhonePlace(Guid AccountId, Place Place, bool IsStanding);

public interface IPlaceBook
{
    Task<bool> KeepAsync(PhonePlace place, TimeSpan freshFor, CancellationToken cancellationToken);

    Task<bool> ForgetAsync(Guid accountId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PhonePlace>?> FindAsync(Place place, int reachMetres, int most, CancellationToken cancellationToken);
}

public static class PlaceErrorCodes
{
    public const string NotKept = "places.not_kept";
}
