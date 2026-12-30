namespace Platform.Identity.Domain.Rules;

public sealed record RefusalReason(string Key, bool NeedsNote, IReadOnlyDictionary<string, string> Texts);
