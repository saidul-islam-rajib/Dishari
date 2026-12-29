namespace Platform.Domain;

public class Result
{
    protected Result(IReadOnlyList<Error> errors) => Errors = errors;

    public IReadOnlyList<Error> Errors { get; }

    public bool Succeeded => Errors.Count == 0;

    public static Result Success() => new([]);

    public static Result Failure(params IReadOnlyList<Error> errors) => new(RequireErrors(errors));

    public static Result<TValue> Success<TValue>(TValue value) => new(value, []);

    public static Result<TValue> Failure<TValue>(params IReadOnlyList<Error> errors) => new(default, RequireErrors(errors));

    public static implicit operator Result(Error error) => Failure(error);

    private static Error[] RequireErrors(IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return errors.Count > 0 ? [.. errors] : throw new ArgumentException("A failure needs an error.", nameof(errors));
    }
}
