using System.Globalization;
using Platform.Dangers;

namespace Platform.Live.Domain.Dangers;

public static class MapCell
{
    private const int KeptDecimals = 6;

    public static string KeyOf(Place place, double cellDegrees)
    {
        ArgumentNullException.ThrowIfNull(place);
        return string.Create(
            CultureInfo.InvariantCulture, $"{IndexOf(place.Latitude, cellDegrees)}_{IndexOf(place.Longitude, cellDegrees)}");
    }

    private static int IndexOf(double value, double cellDegrees) =>
        (int)Math.Floor(Math.Round(value / cellDegrees, KeptDecimals));
}
