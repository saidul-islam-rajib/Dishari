using System.Reflection;

namespace Platform.Application;

public static class PermissionNames
{
    public static IReadOnlyList<string> ReadFrom(Type permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);

        return
        [
            .. permissions.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => (string)field.GetRawConstantValue()!)
                .Order(StringComparer.Ordinal),
        ];
    }
}
