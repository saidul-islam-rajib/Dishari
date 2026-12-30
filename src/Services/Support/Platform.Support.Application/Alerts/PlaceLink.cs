using System.Globalization;
using Platform.Application;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Application.Alerts;

internal static class PlaceLink
{
    private const string CoordinateForm = "0.00000";

    public static string WriteCoordinates(this AlertPlace place, string between) =>
        $"{Write(place.Latitude)}{between}{Write(place.Longitude)}";

    public static string LinkTo(this AlertPlace place, SettingValues values) => values.Text(SupportSettings.MapLink)
        .Replace("{latitude}", Write(place.Latitude), StringComparison.Ordinal)
        .Replace("{longitude}", Write(place.Longitude), StringComparison.Ordinal);

    private static string Write(double degrees) => degrees.ToString(CoordinateForm, CultureInfo.InvariantCulture);
}
