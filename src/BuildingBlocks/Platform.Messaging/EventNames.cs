using System.Reflection;
using System.Text.Json;

namespace Platform.Messaging;

public static class EventNames
{
    private const string ContractsSuffix = "Contracts";
    private const string EventsNamespaceSuffix = ".Events";

    public static IReadOnlyList<Type> FindEvents(Assembly contracts)
    {
        ArgumentNullException.ThrowIfNull(contracts);

        return
        [
            .. contracts.GetExportedTypes()
                .Where(type => type is { IsClass: true, IsAbstract: false })
                .Where(type => type.Namespace?.EndsWith(EventsNamespaceSuffix, StringComparison.Ordinal) == true),
        ];
    }

    public static string TopicOf(Type eventType) => $"{ServiceOf(eventType)}.events";

    public static string NameOf(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        return $"{ServiceOf(eventType)}.{JsonNamingPolicy.KebabCaseLower.ConvertName(eventType.Name)}";
    }

    private static string ServiceOf(Type eventType)
    {
        ArgumentNullException.ThrowIfNull(eventType);
        var parts = eventType.Assembly.GetName().Name!.Split('.');

        return parts.Length > 1 && parts[^1] == ContractsSuffix
            ? JsonNamingPolicy.KebabCaseLower.ConvertName(parts[^2])
            : throw new ArgumentException($"{eventType} is not in a contracts project.", nameof(eventType));
    }
}
