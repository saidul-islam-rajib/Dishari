using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.DangerTypes;

internal sealed class DangerTypeStore(LiveContext context) : IDangerTypeStore
{
    public async Task<IReadOnlyDictionary<string, DangerType>> ReadAsync(CancellationToken cancellationToken) =>
        await context.DangerTypes.AsNoTracking().ToDictionaryAsync(type => type.Key, cancellationToken);

    public Task<DangerType?> FindAsync(string key, CancellationToken cancellationToken) =>
        context.DangerTypes.SingleOrDefaultAsync(type => type.Key == key, cancellationToken);

    public void Add(DangerType type) => context.DangerTypes.Add(type);
}

internal sealed class DangerTypeMapping : IEntityTypeConfiguration<DangerType>
{
    public void Configure(EntityTypeBuilder<DangerType> builder) => builder.HasIndex(type => type.Key).IsUnique();
}

public sealed class DangerTypeFile : IDangerTypeCatalog
{
    private const string TypesResource = "danger-types.json";
    private const string WordsResource = "refused-warning-words.json";

    public DangerTypeFile()
        : this(Read<DangerTypeDefinition[]>(TypesResource), ReadWords())
    {
    }

    public DangerTypeFile(IReadOnlyList<DangerTypeDefinition> types, WarningWords words)
    {
        ArgumentNullException.ThrowIfNull(types);
        var wrong = types
            .SelectMany(type => type.Check(words) is { Succeeded: false, Errors: var errors }
                ? errors.Select(error => $"{type.Key} {error.Code} {string.Join(' ', error.Details.Values)}")
                : [])
            .Concat(types.CountBy(type => type.Key).Where(count => count.Value > 1).Select(count => $"{count.Key} is there twice"))
            .ToArray();

        All = wrong.Length == 0
            ? types
            : throw new InvalidOperationException($"The danger types were refused: {string.Join(", ", wrong)}");
    }

    public IReadOnlyList<DangerTypeDefinition> All { get; }

    public static WarningWords ReadWords() => new(Read<Dictionary<string, IReadOnlyList<string>>>(WordsResource));

    private static T Read<T>(string resource)
    {
        using var stream = typeof(DangerTypeFile).Assembly.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web)!;
    }
}
