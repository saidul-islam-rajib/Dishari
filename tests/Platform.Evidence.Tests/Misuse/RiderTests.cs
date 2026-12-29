using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Riders;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Senders;
using Platform.Evidence.Domain.Trust;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Misuse;

public sealed class RiderTests(Containers containers)
{
    private const double Latitude = 23.8599999;
    private const double Longitude = 90.4599999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Riders_with_a_sign_a_step_or_trust_are_listed_and_new_honest_ones_are_not()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var honest = app.SignIn(out var honestId);
        using var cheat = app.SignIn(out var cheatId);
        app.SignIn(out var warned).Dispose();
        app.SignIn(out var trusted).Dispose();
        await SendAsync(app, honest);
        await SendAsync(app, cheat, pretended: true);
        await staff.StepAsync(warned, StepKind.Warning);
        await TrustAsync(staff, trusted);

        var listed = (await ReadListAsync(staff)).Items;

        listed.Select(rider => rider.AccountId).ShouldBe([cheatId, warned, trusted], ignoreOrder: true);
        listed.Select(rider => rider.AccountId).ShouldNotContain(honestId);
        listed.Single(rider => rider.AccountId == cheatId).Signs.ShouldContain(FraudSign.PretendedPlace);
        listed.Single(rider => rider.AccountId == warned).Step.ShouldBe(StepKind.Warning);
        listed.Single(rider => rider.AccountId == trusted).Trusted.ShouldBeTrue();
        app.Clock.Move(TimeSpan.FromDays(100));
        (await ReadListAsync(staff)).Items.ShouldNotContain(rider => rider.AccountId == cheatId);
    }

    [Fact]
    public async Task A_long_list_has_pages_without_a_gap_or_a_repeat()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        var warned = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();

        foreach (var rider in warned)
        {
            await staff.StepAsync(rider, StepKind.Warning);
        }

        var seen = new List<Guid>();
        Page<RiderView> page;

        do
        {
            page = await ReadListAsync(staff, seen.Count == 0 ? "?size=2" : $"?size=2&before={seen[^1]}");
            seen.AddRange(page.Items.Select(rider => rider.AccountId));
        }
        while (page.HasMore);

        seen.Count.ShouldBe(warned.Length);
        seen.ShouldBe(warned, ignoreOrder: true);
    }

    [Fact]
    public async Task One_rider_shows_the_hardest_step_that_still_counts_and_the_reports()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var phone = app.SignIn(out var rider);
        var first = await SendAsync(app, phone);
        app.Clock.Move(TimeSpan.FromHours(1));
        var second = await SendAsync(app, phone, north: 500);
        await staff.StepAsync(rider, StepKind.Suspension, hours: 1, serious: true);
        await staff.StepAsync(rider, StepKind.Warning);

        (await ReadOneAsync(staff, rider)).Step.ShouldBe(StepKind.Suspension);
        app.Clock.Move(TimeSpan.FromHours(2));
        (await ReadOneAsync(staff, rider)).Step.ShouldBe(StepKind.Warning);

        var page = await ReadReportsAsync(staff, rider, "?size=1");
        (page.Items.Single().Id, page.HasMore).ShouldBe((second.Id, true));
        var rest = await ReadReportsAsync(staff, rider, $"?size=1&after={second.Id}");
        (rest.Items.Single().Id, rest.HasMore).ShouldBe((first.Id, false));
    }

    [Fact]
    public async Task Decided_reports_change_the_trust_that_staff_see()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var phone = app.SignIn(out var rider);
        await SendAsync(app, phone);
        var before = await ReadOneAsync(staff, rider);
        var item = (await staff.TakeAsync()).Item!;
        (await staff.DecideAsync(item.Report.Id, ReviewKind.Reject)).EnsureSuccessStatusCode();

        var after = await ReadOneAsync(staff, rider);

        (before.Rejected, after.Rejected, after.Approved).ShouldBe((0, 1, 0));
        after.Trust.ShouldBeLessThan(before.Trust);
    }

    [Fact]
    public async Task A_report_leads_to_every_rider_who_sent_it()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var one = app.SignIn(out var first);
        using var two = app.SignIn(out var second);
        var lead = await SendAsync(app, one);
        var joined = await SendAsync(app, two);
        joined.JoinedTo.ShouldBe(lead.Id);

        foreach (var id in new[] { lead.Id, joined.Id })
        {
            (await ReadReportersAsync(staff, id)).Select(rider => rider.AccountId)
                .ShouldBe([first, second], ignoreOrder: true);
        }

        (await ReadReportersAsync(staff, Guid.NewGuid())).ShouldBeEmpty();
    }

    [Fact]
    public async Task Somebody_unknown_is_not_found_and_reviewers_alone_see_no_rider()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var reviewer = app.SignIn(out _, Permissions.ReviewReports);
        using var phone = app.SignIn(out var rider);
        var report = await SendAsync(app, phone);

        (await (await staff.GetAsync($"/admin/riders/{Guid.NewGuid()}", Token)).ReadCodesAsync())
            .ShouldBe([SenderErrorCodes.Unknown]);

        foreach (var path in new[]
        {
            "/admin/riders",
            $"/admin/riders/{rider}",
            $"/admin/riders/{rider}/reports",
            $"/admin/reports/{report.Id}/riders",
            "/admin/viewers/stopped",
        })
        {
            (await reviewer.GetAsync(path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Nobody_makes_themselves_trusted()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out var own, Permissions.ManageRiders);

        (await (await TrustAsync(staff, own)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.OwnAccount]);
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        return app;
    }

    private static HttpClient SignInStaff(EvidenceApp app) =>
        app.SignIn(out _, Permissions.ReviewReports, Permissions.ManageRiders);

    private static Task<HttpResponseMessage> TrustAsync(HttpClient staff, Guid rider) =>
        staff.PostAsJsonAsync("/admin/riders/trust", new TrustRider(rider, Trusted: true, "Known"), Token);

    private static async Task<Page<RiderView>> ReadListAsync(HttpClient staff, string query = "") =>
        await (await staff.GetAsync($"/admin/riders{query}", Token)).ReadAsync<Page<RiderView>>();

    private static async Task<RiderView> ReadOneAsync(HttpClient staff, Guid rider) =>
        await (await staff.GetAsync($"/admin/riders/{rider}", Token)).ReadAsync<RiderView>();

    private static async Task<Page<ReportView>> ReadReportsAsync(HttpClient staff, Guid rider, string query) =>
        await (await staff.GetAsync($"/admin/riders/{rider}/reports{query}", Token)).ReadAsync<Page<ReportView>>();

    private static async Task<RiderView[]> ReadReportersAsync(HttpClient staff, Guid report) =>
        await (await staff.GetAsync($"/admin/reports/{report}/riders", Token)).ReadAsync<RiderView[]>();

    private static async Task<ReportView> SendAsync(
        EvidenceApp app, HttpClient phone, double north = 0, bool pretended = false)
    {
        return await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()) with
        {
            Pretended = pretended,
            Place = new PlaceInput(Latitude + (north / Place.MetresPerDegree), Longitude),
        })).ReadAsync<ReportView>();
    }
}
