using Platform.Payments.Application.Bank;

namespace Platform.Payments.Tests.Bank;

public sealed class ReferenceTests
{
    private readonly References _references = new(new Rules());

    [Fact]
    public void A_reference_is_found_however_the_bank_writes_it()
    {
        var reference = _references.Next();
        var spaced = $"{reference[..3]} {reference[3..7]}-{reference[7..]}";

        _references.FindIn(reference).ShouldBe([reference]);
        _references.FindIn($"NPSB/{spaced.ToLowerInvariant()}/RAHIM").ShouldBe([reference]);
        _references.FindIn($"DSHDSH{reference}").ShouldBe([reference]);
        _references.FindIn($"{reference} {reference}").ShouldBe([reference]);
    }

    [Fact]
    public void Two_references_in_one_text_are_both_found()
    {
        string[] both = [_references.Next(), _references.Next()];

        _references.FindIn(string.Join(' ', both)).ShouldBe(both, ignoreOrder: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("DSH")]
    [InlineData("DSHACD")]
    [InlineData("salary december")]
    [InlineData("DSH00000000")]
    public void Other_text_holds_none(string text) => _references.FindIn(text).ShouldBeEmpty();

    [Fact]
    public void One_wrong_letter_or_two_changed_places_are_always_noticed()
    {
        const string letters = "ACDEFGHJKMNPQRTUVWXY34679";
        var reference = _references.Next();

        for (var place = 3; place < reference.Length; place++)
        {
            foreach (var letter in letters.Where(letter => letter != reference[place]))
            {
                _references.FindIn($"{reference[..place]}{letter}{reference[(place + 1)..]}").ShouldBeEmpty();
            }

            if (place + 2 < reference.Length && reference[place] != reference[place + 1])
            {
                _references.FindIn($"{reference[..place]}{reference[place + 1]}{reference[place]}{reference[(place + 2)..]}")
                    .ShouldBeEmpty();
            }
        }
    }

    [Fact]
    public void References_are_not_repeated() =>
        Enumerable.Range(0, 1000).Select(_ => _references.Next()).Distinct().Count().ShouldBe(1000);

    private sealed class Rules : IBankRules
    {
        public string ReferencePrefix => "DSH";

        public IReadOnlyList<BankFormat> Formats => [];
    }
}
