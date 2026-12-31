namespace Platform.Rides.Domain.Trips;

public static class TripErrorCodes
{
    public const string NoFilms = "trips.no_films";
    public const string Unknown = "trips.unknown";
    public const string StateChanged = "trips.state_changed";
    public const string WrongCode = "trips.wrong_code";
    public const string CodeLocked = "trips.code_locked";
    public const string NoMoreCodes = "trips.no_more_codes";
    public const string FarFromGoal = "trips.far_from_goal";
    public const string CodeNeeded = "trips.code_needed";
    public const string TooEarly = "trips.too_early_for_another_rider";
    public const string NoMoreRiders = "trips.no_more_riders";
    public const string PickupPassed = "trips.pickup_passed";
    public const string TooManyChanges = "trips.too_many_changes";
    public const string ChangeGone = "trips.change_gone";
    public const string NoCash = "trips.no_cash";
    public const string UnknownPrice = "booking.unknown_price";
    public const string OldPrice = "booking.old_price";
    public const string Closed = "booking.closed";
    public const string OpenTrip = "booking.open_trip";
    public const string TooManyTrips = "booking.too_many_trips";
    public const string NumberNeeded = "booking.number_needed";
    public const string CheckNeeded = "booking.check_needed";
    public const string OnlineOff = "booking.online_off";
    public const string UnknownRider = "booking.unknown_rider";
    public const string UnknownCase = "ride_checks.unknown";
}
