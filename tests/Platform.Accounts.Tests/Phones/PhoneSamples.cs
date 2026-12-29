using System.Buffers.Text;
using System.Security.Cryptography;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Phones;

namespace Platform.Accounts.Tests.Phones;

internal static class PhoneSamples
{
    public static string Secret(int bytes = 32) => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(bytes));

    public static RegisterPhone Create() => new(Guid.NewGuid().ToString(), Secret(), PhoneSystem.Android, "1.0.0");
}
