namespace Platform.Identity.Domain.Rules;

public sealed record WorkPhotoRefusal(
    string Key, bool NeedsNote, bool ClosesWork, bool OnlyWithHelmet, IReadOnlyDictionary<string, string> Texts);
