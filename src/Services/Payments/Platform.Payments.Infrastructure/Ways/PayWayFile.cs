using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Platform.Payments.Application.Ways;

namespace Platform.Payments.Infrastructure.Ways;

internal sealed class PayWayFile : IPayWays
{
    private const string Resource = "pay-ways.json";

    private static readonly TimeSpan _longestMatch = TimeSpan.FromMilliseconds(200);
    private static readonly JsonSerializerOptions _format =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly Dictionary<string, Regex> _numbers;

    public PayWayFile()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)!;
        var content = JsonSerializer.Deserialize<Content>(stream, _format)!;
        (All, Orders) = (content.Ways, content.Orders);
        _numbers = All.Where(way => way.Number is not null).ToDictionary(
            way => way.Key, way => new Regex(way.Number!, RegexOptions.CultureInvariant, _longestMatch));
    }

    public IReadOnlyList<PayWay> All { get; }

    public IReadOnlyList<OrderKind> Orders { get; }

    public PayWay? Find(string? key) => All.FirstOrDefault(way => way.Key == key);

    public bool IsNumber(PayWay way, string? number) =>
        number is not null && _numbers.TryGetValue(way.Key, out var pattern) && pattern.IsMatch(number);

    private sealed record Content(IReadOnlyList<PayWay> Ways, IReadOnlyList<OrderKind> Orders);
}
