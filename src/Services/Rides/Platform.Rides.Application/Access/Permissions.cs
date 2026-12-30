namespace Platform.Rides.Application.Access;

public static class Permissions
{
    public const string ViewAreas = "ride_areas.view";
    public const string ChangeAreas = "ride_areas.change";
    public const string PauseAreas = "ride_areas.pause";
    public const string ViewPrices = "ride_prices.view";
    public const string ChangePrices = "ride_prices.change";
    public const string RaisePrices = "ride_prices.busy";
    public const string WarnRiders = "ride_notices.manage";
    public const string ManageChecks = "ride_checks.manage";
    public const string DecideFines = "ride_fines.decide";
    public const string CheckRatings = "ride_ratings.check";
}
