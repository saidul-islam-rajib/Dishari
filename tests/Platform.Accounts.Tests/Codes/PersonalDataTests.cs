using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Platform.Accounts.Tests.Running;
using Platform.Persistence;

namespace Platform.Accounts.Tests.Codes;

public sealed class PersonalDataTests
{
    private const string Number = "+8801712345678";
    private readonly string _first = TestKeys.Create();
    private readonly string _second = TestKeys.Create();
    private readonly string _index = TestKeys.Create();

    [Theory]
    [InlineData(Number)]
    [InlineData("")]
    [InlineData("সালমা")]
    public void Protected_text_comes_back(string text)
    {
        var data = Create("a", ("a", _first));

        data.Reveal(data.Protect(text)).ShouldBe(text);
    }

    [Fact]
    public void The_same_text_never_looks_the_same_but_has_one_index()
    {
        var data = Create("a", ("a", _first));

        data.Protect(Number).ShouldNotBe(data.Protect(Number));
        data.Index(Number).ShouldBe(data.Index(Number));
        data.Index(Number).ShouldNotBe(data.Index(Number + "0"));
    }

    [Fact]
    public void Old_content_is_readable_after_the_key_changes_but_not_after_it_is_removed()
    {
        var old = Create("a", ("a", _first)).Protect(Number);

        Create("b", ("a", _first), ("b", _second)).Reveal(old).ShouldBe(Number);
        Should.Throw<CryptographicException>(() => Create("b", ("b", _second)).Reveal(old));
        Should.Throw<CryptographicException>(() => Create("a", ("a", _second)).Reveal(old));
    }

    [Fact]
    public void Changed_or_cut_content_is_refused()
    {
        var data = Create("a", ("a", _first));
        var content = data.Protect(Number);

        for (var position = 0; position < content.Length; position++)
        {
            var changed = (byte[])content.Clone();
            changed[position] ^= 1;
            Should.Throw<CryptographicException>(() => data.Reveal(changed));
            Should.Throw<CryptographicException>(() => data.Reveal(content[..position]));
        }
    }

    [Fact]
    public void Wrong_keys_stop_the_start()
    {
        Validate(Options("a", ("a", _first))).ShouldBeEmpty();
        Validate(Options("b", ("a", _first))).ShouldNotBeEmpty();
        Validate(Options("a", ("a", TestKeys.Create(31)))).ShouldNotBeEmpty();
        Validate(Options("a", ("a", TestKeys.Create(33)))).ShouldNotBeEmpty();
        Validate(Options("a", ("a", "not a key"))).ShouldNotBeEmpty();
        var withoutIndex = Options("a", ("a", _first));
        withoutIndex.IndexKey = "short";
        Validate(withoutIndex).ShouldNotBeEmpty();
    }

    private PersonalData Create(string current, params (string Name, string Key)[] keys) => new(Options(current, keys));

    private PersonalDataOptions Options(string current, params (string Name, string Key)[] keys)
    {
        var options = new PersonalDataOptions { CurrentKey = current, IndexKey = _index };
        Array.ForEach(keys, key => options.Keys[key.Name] = key.Key);
        return options;
    }

    private static List<ValidationResult> Validate(PersonalDataOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
