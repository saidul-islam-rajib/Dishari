using System.Reflection;

namespace Platform.Testing;

public static class PersonalFields
{
    private const string Prefix = "Platform.";

    private static readonly string[] _names =
        ["AccountId", "OwnerId", "ReporterId", "CollectorId", "VisitorId", "RiderId", "SenderId", "PayerId", "EarnerId", "PersonId"];

    public static Type[] FindMissing(IEnumerable<Type> stored, IReadOnlyCollection<Type> given) =>
    [
        .. stored.Distinct().Where(type => !given.Contains(type) && type.FullName!.StartsWith(Prefix, StringComparison.Ordinal) && type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Any(property => _names.Contains(property.Name))),
    ];
}
