using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Live.Contracts.Events;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class SameHoleTests(Containers containers)
{
    private const double Latitude = 23.8099999;
    private const double Longitude = 90.4099999;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Three_reports_of_one_hole_become_one_item_with_one_decision()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var first = await SendAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(5));
        var second = await SendAsync(app, north: 6);
        var third = await SendAsync(app, north: -3, change: report => report with { Direction = null });
        (second.JoinedTo, third.JoinedTo).ShouldBe((first.Id, first.Id));

        var turn = await staff.TakeAsync();
        (turn.Waiting, turn.Item!.Report.Id).ShouldBe((1, first.Id));
        turn.Item.Joined.Select(report => report.Id).ShouldBe([second.Id, third.Id], ignoreOrder: true);

        await staff.DecideAsync(first.Id, ReviewKind.Approve, HoleAt(Latitude));
        (await StatesAsync(staff, first, second, third)).ShouldAllBe(state => state == ReportState.Approved);
        app.ReadAbout(second.Id).ShouldBeEmpty();
        var told = JsonDocument.Parse(app.ReadAbout(first.Id).ShouldHaveSingleItem().Body).RootElement;
        told.GetProperty("seenAt").GetDateTimeOffset().ShouldBeGreaterThan(first.SeenAt.AddMinutes(4));

        await staff.UndoAsync(first.Id, 1);
        (await StatesAsync(staff, first, second, third)).ShouldAllBe(state => state == ReportState.Waiting);
        await staff.TakeAsync();
        await staff.DecideAsync(first.Id, ReviewKind.Reject);
        (await StatesAsync(staff, first, second, third)).ShouldAllBe(state => state == ReportState.Rejected);
    }

    [Theory]
    [InlineData(9.5, true)]
    [InlineData(10.5, false)]
    [InlineData(-9.5, true)]
    [InlineData(-10.5, false)]
    public async Task The_limit_of_metres_decides(double north, bool joins)
    {
        await using var app = await StartAsync();
        var first = await SendAsync(app);
        (await SendAsync(app, north)).JoinedTo.ShouldBe(joins ? first.Id : null);

        await app.SetAsync(EvidenceSettings.JoinMetres, "1");
        (await SendAsync(app, north: 2)).JoinedTo.ShouldBeNull();
    }

    [Fact]
    public async Task Another_direction_height_or_danger_stays_apart()
    {
        await using var app = await StartAsync();
        var first = await SendAsync(app);
        (await SendAsync(app, change: report => report with { Direction = 270 })).JoinedTo.ShouldBeNull();
        (await SendAsync(app, change: report => report with { Height = RoadHeight.Raised })).JoinedTo.ShouldBeNull();
        (await SendAsync(app, change: report => report with { Type = "loose_sand" })).JoinedTo.ShouldBeNull();
        (await SendAsync(app, change: report => report with { Direction = 60 })).JoinedTo.ShouldBe(first.Id);
    }

    [Fact]
    public async Task Of_two_holes_close_together_the_nearest_one_gets_the_report()
    {
        await using var app = await StartAsync();
        var south = await SendAsync(app);
        var north = await SendAsync(app, north: 12);
        north.JoinedTo.ShouldBeNull();
        (await SendAsync(app, north: 5)).JoinedTo.ShouldBe(south.Id);
        (await SendAsync(app, north: 7)).JoinedTo.ShouldBe(north.Id);
    }

    [Fact]
    public async Task Many_reports_at_the_same_moment_make_one_hole()
    {
        await using var app = await StartAsync();
        var sent = await Task.WhenAll(Enumerable.Range(0, 8).Select(number => SendAsync(app, north: number % 2)));

        var lead = sent.Where(report => report.JoinedTo is null).ShouldHaveSingleItem();
        sent.Where(report => report != lead).ShouldAllBe(report => report.JoinedTo == lead.Id);
    }

    [Fact]
    public async Task A_live_hole_takes_new_reports_until_it_is_gone()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var first = await SendAsync(app);
        await staff.TakeAsync();
        await staff.DecideAsync(first.Id, ReviewKind.Approve, HoleAt(Latitude + (30 / Place.MetresPerDegree)));

        var known = await SendAsync(app, north: 30);
        (known.JoinedTo, known.State).ShouldBe((first.Id, ReportState.Approved));
        (await staff.TakeAsync()).Item.ShouldBeNull();

        await FollowAsync(app, new HoleStateChanged(first.Id, 2, Active: false, MergedInto: null));
        var again = await SendAsync(app, north: 30);
        (again.JoinedTo, again.State).ShouldBe((null, ReportState.Waiting));
    }

    [Fact]
    public async Task A_rejected_report_takes_no_others()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var first = await SendAsync(app);
        await staff.TakeAsync();
        await staff.DecideAsync(first.Id, ReviewKind.Reject);

        (await SendAsync(app)).JoinedTo.ShouldBeNull();
    }

    [Fact]
    public async Task Nobody_reviews_a_hole_they_also_reported()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        await SendAsync(app);
        (await (await staff.SendAsync(Create(app, 1))).ReadAsync<ReportView>()).JoinedTo.ShouldNotBeNull();
        (await staff.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));
    }

    [Fact]
    public async Task The_pictures_of_joined_reports_prove_the_hole_even_when_they_come_later()
    {
        await using var app = await StartAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        using var phone = await app.SignInAsync();
        SampleFile[] files = [.. Enumerable.Range(0, 4).Select(_ => new SampleFile())];
        var (joined, late, known, last) = (files[0], files[1], files[2], files[3]);
        await joined.SendAsync(phone);
        await known.SendAsync(phone);
        var lead = await SendAsync(app);
        await phone.SendAsync(Create(app, 1, joined.Id, late.Id));
        await staff.TakeAsync();
        await staff.DecideAsync(lead.Id, ReviewKind.Approve, HoleAt(Latitude));
        (await ReadProofAsync(app, joined)).ShouldBe(lead.Id);

        await late.SendAsync(phone);
        (await ReadProofAsync(app, late)).ShouldBe(lead.Id);
        await phone.SendAsync(Create(app, 1, known.Id, last.Id));
        (await ReadProofAsync(app, known)).ShouldBe(lead.Id);

        await FollowAsync(app, new HoleStateChanged(lead.Id, 2, Active: false, MergedInto: null));
        (await ReadProofAsync(app, joined)).ShouldBeNull();
        await last.SendAsync(phone);
        (await ReadProofAsync(app, last)).ShouldBeNull();
    }

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        await app.SetAsync(EvidenceSettings.JoinMetres, "10");
        return app;
    }

    private static DangerInput HoleAt(double latitude) =>
        ReportSamples.Hole with { Place = new PlaceInput(latitude, Longitude) };

    private static SendReport Create(EvidenceApp app, double north, params Guid[] files) =>
        ReportSamples.Create(app.Clock.GetUtcNow(), files) with
        {
            Place = new PlaceInput(Latitude + (north / Place.MetresPerDegree), Longitude),
        };

    private static async Task<ReportView> SendAsync(
        EvidenceApp app, double north = 0, Func<SendReport, SendReport>? change = null)
    {
        using var phone = app.SignIn(out _);
        var report = Create(app, north);
        return await (await phone.SendAsync(change?.Invoke(report) ?? report)).ReadAsync<ReportView>();
    }

    private static async Task<ReportState[]> StatesAsync(HttpClient staff, params ReportView[] reports)
    {
        var states = new List<ReportState>();

        foreach (var report in reports)
        {
            states.Add((await staff.ReadReportAsync(report.Id)).Report.State);
        }

        return [.. states];
    }

    private static Task FollowAsync(EvidenceApp app, HoleStateChanged change) =>
        new HoleStateConsumer(app.Services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(change, Token);

    private static Task<Guid?> ReadProofAsync(EvidenceApp app, SampleFile file) => app.UseAsync(async services =>
        (await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token))!.ProvesHoleId);
}
