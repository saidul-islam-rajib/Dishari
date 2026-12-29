namespace Platform.Domain;

public sealed class TimeOrderedIdentifierSource(TimeProvider clock) : IIdentifierSource
{
    public Guid Next() => Guid.CreateVersion7(clock.GetUtcNow());
}
