using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class IdentityChecks(DeployedPlatform platform)
{
    private const int MostAnswers = 5;
    private const string Rider = "rider";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_person_becomes_a_rider_and_nobody_else_sees_the_papers()
    {
        var owner = await platform.OpenOwnerAsync();
        var person = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Jamal");
        var other = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Karim");
        var account = (await PlatformClient.SendAsync(person, HttpMethod.Get, "account")).GetProperty("id").GetGuid();
        var opened = await OpenRiderAsync(person);
        var picture = await GivePapersAsync(person, opened);

        using var hidden = await other.GetAsync(PlatformClient.InIdentity($"pictures/{picture}"), Token);
        using var own = await person.GetAsync(PlatformClient.InIdentity($"pictures/{picture}"), Token);
        (hidden.StatusCode, own.StatusCode).ShouldBe((HttpStatusCode.NotFound, HttpStatusCode.OK));

        await PassLessonAsync(person);
        (await PostAsync(person, $"{Rider}/send", new { })).GetProperty("state").GetString().ShouldBe("Waiting");
        await RestartAsync(person);
        var shown = await PostAsync(owner.Client, "admin/papers/open", new { accountId = account });

        foreach (var paper in shown.GetProperty("papers").EnumerateArray())
        {
            await PostAsync(owner.Client, "admin/papers/accept", new { accountId = account, id = paper.GetProperty("id").GetGuid() });
        }

        await PostAsync(owner.Client, "admin/riders/approve", new { accountId = account });

        var answer = await PlatformClient.SendAsync(person, HttpMethod.Get, PlatformClient.InIdentity(Rider));
        answer.GetProperty(Rider).GetProperty("state").GetString().ShouldBe("Approved");
        var work = await PlatformClient.SendAsync(person, HttpMethod.Get, PlatformClient.InIdentity($"{Rider}/work-photo"));
        work.GetProperty("photo").GetProperty("needsHelmet").GetBoolean().ShouldBeTrue();
    }

    internal static async Task<(Guid Vehicle, JsonElement Steps)> OpenRiderAsync(HttpClient person)
    {
        await PostAsync(person, Rider, new { city = "Dhaka", name = "Jamal Uddin" });
        var id = Guid.CreateVersion7();
        var plate = $"Dhaka Metro LA {RandomNumberGenerator.GetInt32(10, 99)}-{RandomNumberGenerator.GetInt32(1000, 9999)}";
        var opened = await PostAsync(person, $"{Rider}/vehicles", new
        {
            id,
            kind = "Motorbike",
            brand = "Yamaha",
            model = "FZS",
            color = "Black",
            year = 2022,
            plate,
            isOwn = true,
        });
        return (id, opened.GetProperty("steps"));
    }

    private async Task RestartAsync(HttpClient person)
    {
        await platform.ComposeAsync("restart", "--timeout", "5", Services.Identity);
        (await Eventually.IsTrueAsync(
            async () =>
            {
                using var answer = await person.GetAsync(PlatformClient.InIdentity(Rider), Token);
                return answer.IsSuccessStatusCode;
            },
            Token)).ShouldBeTrue();
    }

    private static async Task<Guid> GivePapersAsync(HttpClient person, (Guid Vehicle, JsonElement Steps) rider)
    {
        var join = await PlatformClient.SendAsync(person, HttpMethod.Get, PlatformClient.InIdentity("join"));
        var kinds = join.GetProperty("papers").EnumerateArray().ToDictionary(kind => kind.GetProperty("key").GetString()!);
        var last = Guid.Empty;

        foreach (var step in rider.Steps.EnumerateArray())
        {
            var kind = kinds[step.GetProperty("paper").GetString()!];
            var pictures = new List<object>();

            foreach (var side in kind.GetProperty("pictures").EnumerateArray())
            {
                last = await KeepPictureAsync(person);
                pictures.Add(new { side = side.GetString(), picture = last });
            }

            var hasNumber = kind.TryGetProperty("number", out var number) && number.ValueKind == JsonValueKind.String;
            var hasLastDay = kind.GetProperty("hasLastDay").GetBoolean();
            await PostAsync(person, $"{Rider}/papers", new
            {
                id = Guid.CreateVersion7(),
                kind = kind.GetProperty("key").GetString(),
                vehicleId = kind.GetProperty("of").GetString() == "Vehicle" ? rider.Vehicle : (Guid?)null,
                number = hasNumber ? RandomNumberGenerator.GetString("123456789", 10) : null,
                lastDay = hasLastDay ? DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1) : (DateOnly?)null,
                pictures,
            });
        }

        return last;
    }

    private static async Task<Guid> KeepPictureAsync(HttpClient person)
    {
        var id = Guid.CreateVersion7();
        byte[] picture = [0xFF, 0xD8, 0xFF, 0xE0, .. RandomNumberGenerator.GetBytes(200)];
        using var content = new ByteArrayContent(picture);
        using var kept = await person.PutAsync(PlatformClient.InIdentity($"pictures/{id}"), content, Token);
        kept.IsSuccessStatusCode.ShouldBeTrue(await kept.Content.ReadAsStringAsync(Token));
        return id;
    }

    private static async Task PassLessonAsync(HttpClient person)
    {
        var lesson = await PlatformClient.SendAsync(person, HttpMethod.Get, PlatformClient.InIdentity($"{Rider}/lesson"));
        var answers = lesson.GetProperty("questions").EnumerateArray()
            .ToDictionary(question => question.GetProperty("key").GetString()!, _ => 0);

        for (var turn = 1; turn < MostAnswers; turn++)
        {
            var result = await PostAsync(person, $"{Rider}/lesson", new { answers });

            if (result.GetProperty("isPassed").GetBoolean())
            {
                return;
            }

            foreach (var wrong in result.GetProperty("wrong").EnumerateArray())
            {
                answers[wrong.GetProperty("question").GetString()!] = turn;
            }
        }

        Assert.Fail("No answer was right.");
    }

    private static Task<JsonElement> PostAsync(HttpClient client, string path, object body) =>
        PlatformClient.SendAsync(client, HttpMethod.Post, PlatformClient.InIdentity(path), body);
}
