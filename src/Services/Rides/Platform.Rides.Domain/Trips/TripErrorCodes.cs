namespace Platform.Rides.Domain.Trips;

public static class TripErrorCodes
{
    public const string Unknown = "trips.unknown";
    public const string StateChanged = "trips.state_changed";
    public const string UnknownPrice = "booking.unknown_price";
    public const string OldPrice = "booking.old_price";
    public const string Closed = "booking.closed";
    public const string OpenTrip = "booking.open_trip";
    public const string TooManyTrips = "booking.too_many_trips";
    public const string NumberNeeded = "booking.number_needed";
    public const string CheckNeeded = "booking.check_needed";
    public const string OnlineOff = "booking.online_off";
    public const string UnknownCase = "ride_checks.unknown";
}
