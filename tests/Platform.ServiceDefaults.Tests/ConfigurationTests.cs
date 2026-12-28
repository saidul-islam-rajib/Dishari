using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Platform.ServiceDefaults.Configuration;

namespace Platform.ServiceDefaults.Tests;

public sealed class ConfigurationTests
{
    [Fact]
    public void Valid_values_are_read()
    {
        var options = Read(("Sample:Name", "one"), ("Sample:Count", "3"));

        options.Name.ShouldBe("one");
        options.Count.ShouldBe(3);
    }

    [Fact]
    public void Every_missing_value_is_named()
    {
        var failures = Should.Throw<OptionsValidationException>(() => Read()).Failures.ToArray();

        failures.Length.ShouldBe(2);
        failures.ShouldContain(failure => failure.StartsWith("Sample:Name:", StringComparison.Ordinal));
        failures.ShouldContain(failure => failure.StartsWith("Sample:Count:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Sample:Count", "many")]
    [InlineData("Sample:Count", "0")]
    [InlineData("Sample:Count", "10")]
    [InlineData("Sample:Name", " ")]
    [InlineData("Sample:Nmae", "typing mistake")]
    public void A_wrong_value_is_refused(string key, string value)
    {
        var settings = new Dictionary<string, string> { ["Sample:Name"] = "one", ["Sample:Count"] = "3", [key] = value };

        Should.Throw<OptionsValidationException>(() => Read([.. settings.Select(setting => (setting.Key, setting.Value))]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void A_missing_connection_is_named(string? value)
    {
        var configuration = Create(("ConnectionStrings:database", value));

        Should.Throw<OptionsValidationException>(() => configuration.ReadConnection("database"))
            .Message.ShouldContain("ConnectionStrings:database");
    }

    [Fact]
    public void A_wrong_setting_stops_the_service()
    {
        Should.Throw<OptionsValidationException>(() => SampleApp.Build(null, ("Telemetry:Endpont", "typing mistake")));
    }

    [Fact]
    public void A_service_can_replace_a_shared_default()
    {
        SampleApp.Build(null, ("Messaging:Partitions", "2")).Configuration["Messaging:Partitions"].ShouldBe("2");
        SampleApp.Build().Configuration["Messaging:Partitions"].ShouldNotBeNullOrEmpty();
    }

    private static IConfiguration Create(params (string Key, string? Value)[] settings) => new ConfigurationBuilder()
        .AddInMemoryCollection(settings.Select(setting => KeyValuePair.Create(setting.Key, setting.Value)))
        .Build();

    private static SampleOptions Read(params (string Key, string Value)[] settings) =>
        Create([.. settings.Select(setting => (setting.Key, (string?)setting.Value))]).ReadValidated<SampleOptions>("Sample");

    private sealed class SampleOptions
    {
        [Required]
        public string Name { get; set; } = string.Empty;

        [Range(1, 9)]
        public int Count { get; set; }
    }
}
