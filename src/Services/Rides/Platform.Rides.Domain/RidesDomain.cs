using System.Reflection;

namespace Platform.Rides.Domain;

public static class RidesDomain
{
    public static Assembly Assembly { get; } = typeof(RidesDomain).Assembly;
}
