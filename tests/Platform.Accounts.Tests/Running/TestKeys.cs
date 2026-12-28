using System.Security.Cryptography;
using Platform.Persistence;

namespace Platform.Accounts.Tests.Running;

internal static class TestKeys
{
    public static string Content { get; } = Create();

    public static string Index { get; } = Create();

    public static string Create(int bytes = PersonalDataOptions.KeyBytes) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
}
