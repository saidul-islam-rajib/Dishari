namespace Platform.Domain.Tests;

public sealed class ResultTests
{
    private static readonly Error _error = new("sample.wrong", ErrorKind.Invalid);

    [Fact]
    public void A_success_has_no_errors()
    {
        Result.Success().Succeeded.ShouldBeTrue();
        Result.Success().Errors.ShouldBeEmpty();
        Result.Success(5).Value.ShouldBe(5);
        Result.Success(0).Value.ShouldBe(0);
    }

    [Fact]
    public void A_failure_keeps_every_error_in_order()
    {
        var other = new Error("sample.other", ErrorKind.Conflict);

        var result = Result.Failure<int>(_error, other);

        result.Succeeded.ShouldBeFalse();
        result.Errors.ShouldBe([_error, other]);
        Result.Failure(_error, other).Errors.ShouldBe([_error, other]);
    }

    [Fact]
    public void A_failure_has_no_value()
    {
        Should.Throw<InvalidOperationException>(() => Result.Failure<int>(_error).Value);
    }

    [Fact]
    public void A_failure_without_errors_is_refused()
    {
        Should.Throw<ArgumentException>(() => Result.Failure());
        Should.Throw<ArgumentException>(() => Result.Failure<int>());
        Should.Throw<ArgumentNullException>(() => Result.Failure(null!));
    }

    [Fact]
    public void A_success_with_an_empty_value_is_refused()
    {
        Should.Throw<ArgumentNullException>(() => Result.Success<string>(null!));
    }

    [Fact]
    public void Values_and_errors_become_results()
    {
        Result<string> success = "fine";
        Result<string> failure = _error;
        Result plain = _error;

        success.Value.ShouldBe("fine");
        failure.Errors.ShouldBe([_error]);
        plain.Errors.ShouldBe([_error]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void An_error_without_a_code_is_refused(string? code)
    {
        Should.Throw<ArgumentException>(() => new Error(code!, ErrorKind.Invalid));
    }

    [Fact]
    public void Errors_are_compared_by_content()
    {
        var error = Create("limit", 5);

        error.ShouldBe(Create("limit", 5));
        error.GetHashCode().ShouldBe(Create("limit", 5).GetHashCode());
        error.ShouldNotBe(Create("limit", 6));
        error.ShouldNotBe(Create("other", 5));
        error.ShouldNotBe(new Error("sample.wrong", ErrorKind.Invalid, "name"));
        error.ShouldNotBe(new Error("sample.wrong", ErrorKind.Conflict));
        error.Equals(null).ShouldBeFalse();

        static Error Create(string key, int value) =>
            new("sample.wrong", ErrorKind.Invalid, "name", new Dictionary<string, object> { [key] = value });
    }

    [Fact]
    public void Units_are_equal() => Unit.Value.ShouldBe(default);
}
