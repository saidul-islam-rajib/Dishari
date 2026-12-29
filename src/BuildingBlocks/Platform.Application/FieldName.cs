using System.Text.Json;

namespace Platform.Application;

public static class FieldName
{
    public static string ToPublic(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return string.Join('.', name.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
}
