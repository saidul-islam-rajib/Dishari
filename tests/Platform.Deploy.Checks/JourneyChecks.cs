using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class JourneyChecks(DeployedPlatform platform)
{
    private const int TeamSize = 100;
    private const int Rounds = 20;
    private const int StaffShown = 5;
    private const int UsualRecords = Rounds * StaffShown;
    private const string GuestLimit = "gateway.guest_requests";
    private const string PeopleLimit = "gateway.people_records";
    private const string SmsOn = "codes.sms_on";
    private static readonly TimeSpan _slowest = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan _settingsArrive = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan _alertLimit = TimeSpan.FromMinutes(1);
    private static readonly string[] _readerRights = ["staff.view", "settings.view"];
    private static readonly string[] _pages = ["account", "account/permissions", $"admin/staff?size={StaffShown}", "admin/settings"];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task People_and_a_full_team_use_the_system_and_a_large_copy_is_stopped()
    {
        using var people = new PlatformClient(platform);
        var owner = await people.OpenOwnerAsync();

        await UsePhoneAsync(people, owner);
        await UndoSettingAsync(owner);
        var role = await LimitRoleAsync(people, owner);
        var team = await GatherTeamAsync(people, owner, role);
        await WorkTogetherAsync(team);
        await StopLargeCopyAsync(owner, team[0], team[1]);
    }

    private static async Task UsePhoneAsync(PlatformClient people, StaffPerson owner)
    {
        var number = PlatformClient.NewNumber();
        var phone = await people.SignUpAsync(number, "Salma");
        var account = await PlatformClient.SendAsync(phone, HttpMethod.Get, "account");
        account.GetProperty("name").GetString().ShouldBe("Salma");
        account.GetProperty("number").GetString().ShouldBe(number);
        (await phone.GetAsync("admin/staff", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await PlatformClient.ChangeSettingAsync(owner.Client, SmsOn, "false");
        await Task.Delay(_settingsArrive, Token);
        var called = await people.SignUpAsync(PlatformClient.NewNumber(), "Karim", "Call");
        (await PlatformClient.SendAsync(called, HttpMethod.Get, "account")).GetProperty("name").GetString().ShouldBe("Karim");
        await PlatformClient.ChangeSettingAsync(owner.Client, SmsOn, "true");

        await PlatformClient.SendAsync(phone, HttpMethod.Post, "sessions/sign-out-everywhere", new { });
    }

    private static async Task UndoSettingAsync(StaffPerson owner)
    {
        var before = await PlatformClient.ReadSettingAsync(owner.Client, GuestLimit);
        var changed = await PlatformClient.ChangeSettingAsync(owner.Client, GuestLimit, "5000");
        changed.GetProperty("value").GetString().ShouldBe("5000");
        var version = changed.GetProperty("version").GetInt32();
        var undone = await PlatformClient.SendAsync(
            owner.Client,
            HttpMethod.Post,
            "admin/settings/undo",
            new { key = GuestLimit, change = version, version, reason = "Check" });
        undone.GetProperty("value").GetString().ShouldBe(before.GetProperty("value").GetString());
    }

    private static async Task<Guid> LimitRoleAsync(PlatformClient people, StaffPerson owner)
    {
        var role = (await PlatformClient.SendAsync(
            owner.Client,
            HttpMethod.Post,
            "admin/roles",
            new { name = "Reader", permissions = _readerRights, reason = "Check" })).GetProperty("id").GetGuid();
        var reader = await people.InviteAsync(owner, "Reader");
        (await reader.Client.GetAsync("admin/staff", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await GiveAsync(owner, role, reader);
        (await reader.Client.GetAsync("admin/staff", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await reader.Client.GetAsync("admin/audit", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        return role;
    }

    private static async Task<StaffPerson[]> GatherTeamAsync(PlatformClient people, StaffPerson owner, Guid role)
    {
        await PlatformClient.ChangeSettingAsync(owner.Client, GuestLimit, "100000");
        await PlatformClient.ChangeSettingAsync(owner.Client, "gateway.phone_requests", "10000");
        await Task.Delay(_settingsArrive, Token);
        var team = new ConcurrentBag<StaffPerson>();
        await Parallel.ForEachAsync(
            Enumerable.Range(1, TeamSize),
            new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = Token },
            async (number, _) => team.Add(await people.InviteAsync(owner, $"Person {number}")));

        foreach (var person in team)
        {
            await GiveAsync(owner, role, person);
        }

        return [.. team];
    }

    private async Task WorkTogetherAsync(StaffPerson[] team)
    {
        var times = new ConcurrentBag<TimeSpan>();
        var failures = new ConcurrentBag<string>();

        await Task.WhenAll(team.Select(async person =>
        {
            for (var round = 0; round < Rounds; round++)
            {
                foreach (var page in _pages)
                {
                    var watch = Stopwatch.StartNew();
                    using var response = await person.Client.GetAsync(page, Token);
                    await response.Content.ReadAsByteArrayAsync(Token);
                    times.Add(watch.Elapsed);

                    if (!response.IsSuccessStatusCode)
                    {
                        failures.Add($"{page}: {(int)response.StatusCode}");
                    }
                }
            }
        }));

        failures.ShouldBeEmpty(failures.IsEmpty ? null : await platform.ReadErrorsAsync());
        times.Count.ShouldBe(TeamSize * Rounds * _pages.Length);
        var usual = times.Order().ElementAt(times.Count * 95 / 100);
        TestContext.Current.TestOutputHelper?.WriteLine("95 of 100 answers came within {0} ms", usual.TotalMilliseconds);
        usual.ShouldBeLessThan(_slowest);
        (await platform.ComposeAsync("logs", "database")).ShouldNotContain("too many clients");
    }

    private async Task StopLargeCopyAsync(StaffPerson owner, StaffPerson thief, StaffPerson other)
    {
        await PlatformClient.ChangeSettingAsync(
            owner.Client, PeopleLimit, (2 * UsualRecords).ToString(CultureInfo.InvariantCulture));
        await Task.Delay(_settingsArrive, Token);
        (await Eventually.IsTrueAsync(
            async () => (await thief.Client.GetAsync("admin/staff?size=30", Token)).StatusCode
                == HttpStatusCode.TooManyRequests,
            Token,
            _alertLimit)).ShouldBeTrue();
        var stopped = Stopwatch.StartNew();

        (await thief.Client.GetAsync("account", Token)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await other.Client.GetAsync("account", Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Eventually.IsTrueAsync(
            () => Task.FromResult(platform.Alerts.Has("LargeCopyStopped", "firing", "too many records")),
            Token,
            _alertLimit - stopped.Elapsed)).ShouldBeTrue(
            await platform.AskMetricsAsync("platform_people_copies_stopped_total"));
    }

    private static Task GiveAsync(StaffPerson owner, Guid role, StaffPerson person) => PlatformClient.SendAsync(
        owner.Client,
        HttpMethod.Post,
        "admin/roles/give",
        new { roleId = role, accountId = person.Account, reason = "Check" });
}
