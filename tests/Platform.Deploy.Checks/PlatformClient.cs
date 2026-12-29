using System.Buffers.Text;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using OtpNet;
using Platform.Testing;

namespace Platform.Deploy.Checks;

internal static class Services
{
    public const string Accounts = "accounts";
    public const string Live = "live";
    public const string Evidence = "evidence";
}

internal sealed record StaffPerson(Guid Account, string Number, HttpClient Client);

internal sealed class PlatformClient(DeployedPlatform platform) : IDisposable
{
    private const int SmallestPart = 5 * 1024 * 1024;
    private const string Password = "slow rickshaw 47";
    public const string GuestLimit = "gateway.guest_requests";
    private static readonly Dictionary<string, string> _manyRequests = new()
    {
        [GuestLimit] = "100000",
        ["gateway.phone_requests"] = "10000",
    };

    private static readonly TimeSpan _codePeriod = TimeSpan.FromSeconds(30);
    private static int _numbers;

    private readonly List<HttpClient> _clients = [];

    public static TimeSpan SettingsArrive { get; } = TimeSpan.FromSeconds(12);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static string NewNumber() => $"+88017{Interlocked.Increment(ref _numbers):D8}";

    public HttpClient Open(string? accessToken = null)
    {
        var client = new HttpClient { BaseAddress = new Uri(platform.Gateway, $"/api/{Services.Accounts}/") };

        if (accessToken is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        lock (_clients)
        {
            _clients.Add(client);
        }

        return client;
    }

    public async Task<HttpClient> SignUpAsync(string number, string name, string channel = "Sms")
    {
        using var guest = Open();
        var secret = CreateSecret();
        var phone = await SendAsync(guest, HttpMethod.Post, "phones", new
        {
            installId = Guid.NewGuid(),
            secret,
            system = "Android",
            appVersion = "1.0.0",
        });
        var phoneId = phone.GetProperty("phoneId").GetGuid();
        var request = await SendAsync(
            guest, HttpMethod.Post, "codes", new { phone = new { phoneId, secret }, number, language = "en" });
        request.GetProperty("channel").GetString().ShouldBe(channel);
        var digits = request.GetProperty("digits").GetInt32();

        return await ExchangeAsync(guest, new Dictionary<string, string>
        {
            ["grant_type"] = "phone_code",
            ["phone_id"] = phoneId.ToString(),
            ["phone_secret"] = secret,
            ["request_id"] = request.GetProperty("requestId").GetString()!,
            ["code"] = await ReadCodeAsync(guest, number, digits),
            ["name"] = name,
        });
    }

    public async Task<StaffPerson> OpenOwnerAsync()
    {
        using var guest = Open();
        var number = NewNumber();
        var setupCode = platform.ReadSecret("OWNER_SETUP_CODE");
        return await JoinAsync(
            await SendAsync(guest, HttpMethod.Post, "staff/first-owner", new { setupCode, name = "Owner", number }), number);
    }

    public async Task<StaffPerson> InviteAsync(StaffPerson owner, string name)
    {
        var number = NewNumber();
        return await JoinAsync(
            await SendAsync(owner.Client, HttpMethod.Post, "admin/staff", new { name, number, reason = "Joins" }), number);
    }

    public static string InEvidence(string path) => $"/api/{Services.Evidence}/{path}";

    public static Task StateAgeAsync(HttpClient person) =>
        SendAsync(person, HttpMethod.Post, "account/age", new { birthDate = "1990-01-01" });

    public static async Task<Guid> UploadAsync(HttpClient person, byte[] content, string contentType = "image/jpeg")
    {
        var id = Guid.CreateVersion7();
        var part = Convert.ToHexStringLower(SHA256.HashData(content));
        var start = new
        {
            id,
            contentType,
            bytes = content.Length,
            partBytes = SmallestPart,
            fingerprint = Convert.ToHexStringLower(SHA256.HashData(Convert.FromHexString(part))),
        };
        string? answer = null;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                using var response = await person.PostAsJsonAsync(InEvidence("uploads"), start, Token);
                answer = await response.Content.ReadAsStringAsync(Token);
                return response.IsSuccessStatusCode;
            },
            Token)).ShouldBeTrue(answer);
        using var request = new HttpRequestMessage(HttpMethod.Put, InEvidence($"uploads/{id}/parts/1"))
        {
            Content = new ByteArrayContent(content),
        };
        request.Headers.Add("Part-Fingerprint", part);
        (await person.SendAsync(request, Token)).EnsureSuccessStatusCode();
        await SendAsync(person, HttpMethod.Post, InEvidence("uploads/finish"), new { id });
        return id;
    }

    public static async Task<string?> ReadStateAsync(HttpClient person, Guid upload) =>
        (await SendAsync(person, HttpMethod.Get, InEvidence($"uploads/{upload}"))).GetProperty("state").GetString();

    public static string InLive(string path) => $"/api/{Services.Live}/{path}";

    public static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await client.SendAsync(request, Token);
        var text = await response.Content.ReadAsStringAsync(Token);
        response.IsSuccessStatusCode.ShouldBeTrue($"{method} {path}: {(int)response.StatusCode} {text}");
        return text.Length == 0 ? default : JsonElement.Parse(text);
    }

    public static async Task<Guid> AddRoleAsync(StaffPerson owner, string name, params string[] permissions) =>
        (await SendAsync(owner.Client, HttpMethod.Post, "admin/roles", new { name, permissions, reason = "Check" }))
            .GetProperty("id").GetGuid();

    public static Task GiveAsync(StaffPerson owner, Guid role, StaffPerson person) =>
        SendAsync(
            owner.Client,
            HttpMethod.Post,
            "admin/roles/give",
            new { roleId = role, accountId = person.Account, reason = "Check" });

    public static async Task<Guid> AddHoleAsync(HttpClient client, double latitude, double longitude)
    {
        var id = Guid.NewGuid();
        await SendAsync(client, HttpMethod.Post, InLive("admin/dangers"), new
        {
            id,
            danger = new
            {
                type = "pothole",
                place = new { latitude, longitude },
                direction = 90,
                size = new { depthCm = 9, sharpEdge = false },
            },
            reason = "Check",
        });
        return id;
    }

    public static async Task<JsonElement> ReadSettingAsync(HttpClient client, string key) =>
        (await SendAsync(client, HttpMethod.Get, "admin/settings"))
            .EnumerateArray().Single(setting => setting.GetProperty("key").GetString() == key);

    public static async Task<JsonElement> ChangeSettingAsync(HttpClient client, string key, string value)
    {
        var version = (await ReadSettingAsync(client, key)).GetProperty("version").GetInt32();
        return await SendAsync(client, HttpMethod.Put, "admin/settings", new { key, value, version, reason = "Check" });
    }

    public static async Task AllowManyAsync(StaffPerson owner)
    {
        foreach (var (key, value) in _manyRequests)
        {
            if ((await ReadSettingAsync(owner.Client, key)).GetProperty("value").GetString() != value)
            {
                await ChangeSettingAsync(owner.Client, key, value);
            }
        }

        await Task.Delay(SettingsArrive, Token);
    }

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private async Task<StaffPerson> JoinAsync(JsonElement invitation, string number)
    {
        using var guest = Open();
        var token = invitation.GetProperty("token").GetString();
        var secret = (await SendAsync(guest, HttpMethod.Post, "staff/invitation", new { token }))
            .GetProperty("secret").GetString()!;
        var codes = new Totp(Base32Encoding.ToBytes(secret));
        var now = DateTime.UtcNow;
        await SendAsync(
            guest, HttpMethod.Post, "staff/join", new { token, password = Password, code = codes.ComputeTotp(now) });
        var client = await ExchangeAsync(guest, new Dictionary<string, string>
        {
            ["grant_type"] = "staff",
            ["number"] = number,
            ["password"] = Password,
            ["code"] = codes.ComputeTotp(now + _codePeriod),
        });
        return new StaffPerson(invitation.GetProperty("accountId").GetGuid(), number, client);
    }

    private async Task<HttpClient> ExchangeAsync(HttpClient guest, Dictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await guest.PostAsync("connect/token", content, Token);
        var text = await response.Content.ReadAsStringAsync(Token);
        response.IsSuccessStatusCode.ShouldBeTrue(text);
        return Open(JsonElement.Parse(text).GetProperty("access_token").GetString());
    }

    private static async Task<string> ReadCodeAsync(HttpClient guest, string number, int digits)
    {
        string? code = null;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                var message = (await SendAsync(guest, HttpMethod.Get, "pretend/messages")).EnumerateArray()
                    .LastOrDefault(sent => sent.GetProperty("number").GetString() == number);
                code = message.ValueKind == JsonValueKind.Undefined
                    ? null
                    : message.GetProperty("text").GetString()!.Split(' ')
                        .FirstOrDefault(word => word.Length == digits && word.All(char.IsAsciiDigit));
                return code is not null;
            },
            Token)).ShouldBeTrue();
        return code!;
    }

    private static string CreateSecret() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
