using Platform.Accounts.Domain.Accounts;

namespace Platform.Accounts.Domain.Agreements;

public static class AgreementErrorCodes
{
    public const string Unknown = "agreements.unknown";
    public const string UnknownVersion = "agreements.unknown_version";
    public const string Needed = "agreements.needed";
}

public sealed class AgreementAnswer
{
    public required AccountId AccountId { get; init; }

    public required Guid AnswerId { get; init; }

    public required string Key { get; init; }

    public required int Version { get; init; }

    public required bool Accepted { get; init; }

    public required string Language { get; init; }

    public required DateTimeOffset AnsweredAt { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    public static AgreementAnswer? FindLatest(IEnumerable<AgreementAnswer> answers, string key) =>
        answers.Where(answer => answer.Key == key)
            .OrderBy(answer => answer.AnsweredAt)
            .ThenBy(answer => answer.ReceivedAt)
            .LastOrDefault();
}
