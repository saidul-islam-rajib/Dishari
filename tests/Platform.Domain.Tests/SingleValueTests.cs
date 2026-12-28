namespace Platform.Domain.Tests;

public sealed class SingleValueTests
{
    [Fact]
    public void Values_are_compared_by_content_and_type()
    {
        new Name("a").ShouldBe(new Name("a"));
        new Name("a").ShouldNotBe(new Name("b"));
        new Name("a").Equals((object)new Code("a")).ShouldBeFalse();
    }

    [Fact]
    public void An_empty_value_is_refused()
    {
        Should.Throw<ArgumentNullException>(() => new Name(null!));
    }

    [Fact]
    public void A_private_value_can_hide_its_text()
    {
        new Name("a").ToString().ShouldBe("a");
        new Code("a").ToString().ShouldBe("hidden");
    }

    private sealed record Name(string Text) : SingleValue<string>(Text);

    private sealed record Code(string Text) : SingleValue<string>(Text)
    {
        protected override string Describe() => "hidden";
    }
}
