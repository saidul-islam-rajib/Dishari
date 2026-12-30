namespace Platform.Identity.Domain.People;

public sealed record PersonStanding(bool IsChecked, bool? IsWoman)
{
    public static PersonStanding None { get; } = new(false, null);
}
