namespace Platform.Domain;

public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    internal Result(TValue? value, IReadOnlyList<Error> errors)
        : base(errors)
    {
        if (Succeeded)
        {
            ArgumentNullException.ThrowIfNull(value);
        }

        _value = value;
    }

    public TValue Value => Succeeded
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    public static implicit operator Result<TValue>(TValue value) => Success(value);

    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);
}
