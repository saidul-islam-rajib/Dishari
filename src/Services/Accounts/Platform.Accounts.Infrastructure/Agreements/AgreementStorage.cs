using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Agreements;
using Platform.Accounts.Infrastructure.Messages;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Agreements;

internal sealed class AnswerStore(AccountsContext context) : IAnswerStore
{
    public async Task<IReadOnlyList<AgreementAnswer>> ListAsync(AccountId accountId, CancellationToken cancellationToken) =>
        await context.AgreementAnswers.AsNoTracking()
            .Where(answer => answer.AccountId == accountId)
            .OrderBy(answer => answer.AnsweredAt)
            .ToListAsync(cancellationToken);

    public void Add(AgreementAnswer answer) => context.AgreementAnswers.Add(answer);
}

internal sealed class AgreementAnswerMapping : IEntityTypeConfiguration<AgreementAnswer>
{
    public void Configure(EntityTypeBuilder<AgreementAnswer> builder)
    {
        builder.HasKey(answer => new { answer.AccountId, answer.AnswerId });
        builder.HasOne<Account>().WithMany().HasForeignKey(answer => answer.AccountId);
    }
}

internal sealed class AgreementFiles : IAgreements
{
    private const string List = "agreements.json";
    private const string TextPrefix = "agreements/";
    private const string TextSuffix = ".md";
    private const string TitleMark = "# ";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Dictionary<string, AgreementText> _texts = typeof(AgreementFiles).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(TextPrefix, StringComparison.Ordinal))
        .ToDictionary(name => name[TextPrefix.Length..^TextSuffix.Length].Replace('\\', '/'), ReadText);

    public IReadOnlyList<Agreement> All { get; } = JsonSerializer.Deserialize<Agreement[]>(ReadFile(List), _format)!;

    public AgreementText Read(string key, string? language) =>
        _texts.GetValueOrDefault($"{language}/{key}") ?? _texts[$"{MessageTextFiles.DefaultLanguage}/{key}"];

    private static AgreementText ReadText(string resource)
    {
        var parts = ReadFile(resource).ReplaceLineEndings("\n").Split('\n', 2);
        return new AgreementText(parts[0][TitleMark.Length..], parts[1].Trim());
    }

    private static string ReadFile(string resource)
    {
        using var reader = new StreamReader(typeof(AgreementFiles).Assembly.GetManifestResourceStream(resource)!);
        return reader.ReadToEnd();
    }
}
