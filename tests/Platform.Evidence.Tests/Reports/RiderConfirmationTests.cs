using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Senders;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class RiderConfirmationTests(Containers containers)
{
    private const double Latitude = 23.8199999;
    private const double Longitude = 90.4199999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_third_rider_puts_the_hole_on_the_map()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        var first = await SendAsync(app, accuracy: 5);
        (await SendAsync(app, north: 4, accuracy: 10)).State.ShouldBe(ReportState.Waiting);
        app.ReadAbout(first.Id).ShouldBeEmpty();

        var third = await SendAsync(app, north: 4, accuracy: null);
        (third.JoinedTo, third.State).ShouldBe((first.Id, ReportState.Approved));

        var told = JsonDocument.Parse(app.ReadAbout(first.Id).ShouldHaveSingleItem().Body).RootElement;
        told.GetProperty("approved").GetBoolean().ShouldBeTrue();
        told.GetProperty("decidedBy").ValueKind.ShouldBe(JsonValueKind.Null);
        var kept = await staff.ReadReportAsync(first.Id);
        kept.Report.State.ShouldBe(ReportState.Approved);
        kept.Joined.ShouldAllBe(report => report.State == ReportState.Approved);
        var decision = kept.Decisions.ShouldHaveSingleItem();
        (decision.ReviewerId, decision.Kind).ShouldBe((null, ReviewKind.Approve));
        (await staff.TakeAsync()).Item.ShouldBeNull();

        (await staff.UndoAsync(first.Id, 1)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app)).State.ShouldBe(ReportState.Waiting);
    }

    [Fact]
    public async Task One_rider_who_reports_three_times_waits_for_the_team()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn(out _);
        var first = await SendAsync(app, rider);
        app.Clock.Move(TimeSpan.FromMinutes(10));
        await SendAsync(app, rider);
        app.Clock.Move(TimeSpan.FromMinutes(31));
        (await SendAsync(app, rider)).State.ShouldBe(ReportState.Waiting);

        var item = (await staff.TakeAsync()).Item!;
        (item.Report.Id, item.Support).ShouldBe((first.Id, new Support(1, 2)));
    }

    [Fact]
    public async Task While_the_team_checks_everything_no_number_of_riders_is_enough()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.ReviewOn, "true");
        using var staff = SignInStaff(app);
        using var trusted = app.SignIn(out var id);
        await staff.TrustAsync(id, trusted: true);
        await SendAsync(app, trusted);

        foreach (var _ in Enumerable.Range(0, 3))
        {
            (await SendAsync(app)).State.ShouldBe(ReportState.Waiting);
        }

        (await staff.TakeAsync()).Item!.Support.ShouldBe(new Support(4, 4));

        await app.SetAsync(EvidenceSettings.ReviewOn, "false");
        (await SendAsync(app)).State.ShouldBe(ReportState.Approved);
    }

    [Fact]
    public async Task The_number_of_riders_can_change()
    {
        await using var app = await StartAsync();
        await app.SetAsync(EvidenceSettings.RidersNeeded, "2");
        await SendAsync(app);
        (await SendAsync(app)).State.ShouldBe(ReportState.Approved);
    }

    [Fact]
    public async Task One_trusted_rider_is_enough_until_the_trust_ends()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        using var rider = app.SignIn(out var id);
        await staff.TrustAsync(id, trusted: true);
        (await SendAsync(app, rider)).State.ShouldBe(ReportState.Approved);

        await staff.TrustAsync(id, trusted: false);
        (await SendAsync(app, rider, north: 40)).State.ShouldBe(ReportState.Waiting);
    }

    [Fact]
    public async Task A_hole_that_a_person_could_not_judge_stays_with_people()
    {
        await using var app = await StartAsync();
        using var staff = SignInStaff(app);
        var first = await SendAsync(app);
        await staff.TakeAsync();
        await staff.DecideAsync(first.Id, ReviewKind.CantTell);

        await SendAsync(app);
        (await SendAsync(app)).State.ShouldBe(ReportState.Waiting);
    }

    [Fact]
    public async Task Only_staff_with_the_right_can_trust_a_rider()
    {
        await using var app = await StartAsync();
        using var reviewer = app.SignIn(out _, Permissions.ReviewReports);
        (await reviewer.TrustAsync(Guid.NewGuid(), trusted: true)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var staff = SignInStaff(app);
        (await staff.TrustAsync(Guid.Empty, trusted: true)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        await app.SetAsync(EvidenceSettings.ReviewOn, "false");
        await app.SetAsync(EvidenceSettings.NewRiderDays, "0");
        return app;
    }

    private static HttpClient SignInStaff(EvidenceApp app) =>
        app.SignIn(out _, Permissions.ReviewReports, Permissions.ManageRiders);

    private static async Task<ReportView> SendAsync(EvidenceApp app, double north = 0, double? accuracy = 6)
    {
        using var phone = app.SignIn(out _);
        return await SendAsync(app, phone, north, accuracy);
    }

    private static async Task<ReportView> SendAsync(
        EvidenceApp app, HttpClient phone, double north = 0, double? accuracy = 6) =>
        await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()) with
        {
            Place = new PlaceInput(Latitude + (north / Place.MetresPerDegree), Longitude),
            AccuracyMetres = accuracy,
            PhoneMetres = 0,
        })).ReadAsync<ReportView>();
}

internal static class TrustRequests
{
    public static Task<HttpResponseMessage> TrustAsync(this HttpClient staff, Guid rider, bool trusted) =>
        staff.PostAsJsonAsync(
            "/admin/riders/trust", new TrustRider(rider, trusted, "Test"), TestContext.Current.CancellationToken);
}
