namespace Platform.Domain;

public abstract record SingleValue<TValue>
    where TValue : notnull
{
    protected SingleValue(TValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    public TValue Value { get; }

    public sealed override string ToString() => Describe();

    protected virtual string Describe() => Value.ToString() ?? string.Empty;
}
