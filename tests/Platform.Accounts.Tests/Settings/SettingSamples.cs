using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Infrastructure;
using Platform.Settings;
using Platform.Settings.Contracts;

namespace Platform.Accounts.Tests.Settings;

internal static class SettingSamples
{
    public const string Service = "holes";
    public const string Key = "holes.warning_metres";

    public static IReadOnlyList<DeclaredSetting> Own { get; } =
        SettingDeclarations.ReadFrom(typeof(AccountsInfrastructure).Assembly);

    public static Guid Admin { get; } = Guid.CreateVersion7();

    public static IReadOnlyDictionary<string, SettingText> Texts { get; } =
        new Dictionary<string, SettingText> { ["en"] = new("Warning distance", "Metres before the hole") };

    public static SettingDefinition Define(
        decimal minimum = 50,
        decimal maximum = 500,
        string value = "150",
        SettingAudience audience = SettingAudience.Everyone,
        string key = Key) => SettingDefinition.Create(
            key,
            new SettingRules(SettingKind.WholeNumber, minimum, maximum),
            value,
            audience,
            Texts).Value;

    public static DeclaredSetting Declare(
        string key,
        DeclaredAudience audience = DeclaredAudience.Services,
        decimal maximum = 500,
        string value = "150") => new(
            key,
            DeclaredKind.WholeNumber,
            value,
            audience,
            new Dictionary<string, DeclaredText> { ["en"] = new("Name", "Help") },
            Minimum: 50,
            Maximum: maximum);

    public static ChangeStamp Stamp(string? reason = null) =>
        new(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, Admin, reason);
}
