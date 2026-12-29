using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers;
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

public sealed class DecisionTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_approved_hole_is_told_once_and_the_undo_takes_it_back()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out var reviewer, Permissions.ReviewReports);
        var report = await TakeNewAsync(app, phone, staff);

        var hole = ReportSamples.Hole with { Lane = RoadLane.Middle };
        var decision = await (await staff.DecideAsync(report, ReviewKind.Approve, hole, null)).ReadAsync<DecisionView>();
        var again = await (await staff.DecideAsync(report, ReviewKind.Approve, hole, null)).ReadAsync<DecisionView>();
        (again.Number, again.DecidedAt).ShouldBe((decision.Number, decision.DecidedAt.AddTicks(-(decision.DecidedAt.Ticks % 10))));
        (await staff.ReadReportAsync(report)).Report.State.ShouldBe(ReportState.Approved);

        (await staff.UndoAsync(report, decision.Number)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await staff.UndoAsync(report, decision.Number)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.DecidedLater]);
        (await staff.TakeAsync()).Item!.Report.Id.ShouldBe(report);

        var told = app.ReadAbout(report);
        told.Select(sent => sent.Name).ShouldAllBe(name => name == "Platform.Evidence.Contracts.Events.HoleDecided");
        told.Select(sent => JsonDocument.Parse(sent.Body).RootElement)
            .Select(body => (body.GetProperty("number").GetInt32(), body.GetProperty("approved").GetBoolean(), body.GetProperty("decidedBy").GetGuid()))
            .ShouldBe([(1, true, reviewer), (2, false, reviewer)]);
        var details = JsonDocument.Parse(told[0].Body).RootElement.GetProperty("details");
        (details.GetProperty("source").GetString(), details.GetProperty("latitude").GetDouble()).ShouldBe(("Rider", 23.80012));
        details.GetProperty("lane").GetString().ShouldBe("Middle");
    }

    [Fact]
    public async Task A_rejected_report_warns_nobody_and_says_who_and_why()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out var reviewer, Permissions.ReviewReports);
        var report = await TakeNewAsync(app, phone, staff);

        await staff.DecideAsync(report, ReviewKind.Reject, reason: " Only a shadow ");

        var shown = await staff.ReadReportAsync(report);
        shown.Report.State.ShouldBe(ReportState.Rejected);
        var decision = shown.Decisions.ShouldHaveSingleItem();
        (decision.Kind, decision.Reason, decision.ReviewerId, decision.Hole).ShouldBe((ReviewKind.Reject, "Only a shadow", reviewer, null));
        app.ReadAbout(report).ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unclear_report_goes_to_another_person_and_then_closes()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        await app.SetAsync(EvidenceSettings.UnsureReviewers, "2");
        var report = await TakeNewAsync(app, phone, first);

        await first.DecideAsync(report, ReviewKind.CantTell);
        (await first.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));
        (await second.TakeAsync()).Item!.Report.Id.ShouldBe(report);
        await second.DecideAsync(report, ReviewKind.CantTell);
        (await second.ReadReportAsync(report)).Report.State.ShouldBe(ReportState.Unsure);

        (await second.UndoAsync(report, 2)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await first.TakeAsync()).Item.ShouldBeNull();
        (await second.TakeAsync()).Item!.Report.Id.ShouldBe(report);
        (await second.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.ReadReportAsync(report)).Decisions.Select(decision => decision.Number).ShouldBe([1, 2, 4]);
    }

    [Fact]
    public async Task A_wrong_decision_is_refused_and_the_report_stays_with_the_reviewer()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        using var other = app.SignIn(out _, Permissions.ReviewReports);
        var report = await TakeNewAsync(app, phone, staff);

        await ShouldBeRefusedAsync(staff.DecideAsync(report, ReviewKind.Approve, reason: null), RequestErrorCodes.Required, RequestErrorCodes.Required);
        await ShouldBeRefusedAsync(staff.DecideAsync(report, ReviewKind.Reject, ReportSamples.Hole), ReviewErrorCodes.NoHole);
        await ShouldBeRefusedAsync(staff.DecideAsync(report, ReviewKind.Reject, reason: " "), RequestErrorCodes.Required);
        await ShouldBeRefusedAsync(
            staff.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole with { Size = null }), DangerErrorCodes.SizeNeeded);
        await ShouldBeRefusedAsync(
            staff.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole with { Type = "unheard_of" }), DangerTypeErrorCodes.Unknown);
        await ShouldBeRefusedAsync(other.DecideAsync(report, ReviewKind.Reject), ReviewErrorCodes.NotHeld);
        await ShouldBeRefusedAsync(other.DecideAsync(Guid.NewGuid(), ReviewKind.Reject), ReportErrorCodes.Unknown);
        await ShouldBeRefusedAsync(other.UndoAsync(report, 1), ReportErrorCodes.Unknown);
        (await phone.DecideAsync(report, ReviewKind.Reject)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await phone.UndoAsync(report, 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await phone.GetAsync($"/admin/reports/{report}", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await staff.GetAsync($"/admin/reports/{Guid.NewGuid()}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await staff.TakeAsync()).Item!.Report.Id.ShouldBe(report);

        static async Task ShouldBeRefusedAsync(Task<HttpResponseMessage> answer, params string[] codes) =>
            (await (await answer).ReadCodesAsync()).ShouldBe(codes);
    }

    [Fact]
    public async Task Two_decisions_at_once_leave_only_one()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var report = await TakeNewAsync(app, phone, staff);

        await Task.WhenAll(
            staff.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole),
            staff.DecideAsync(report, ReviewKind.Reject));

        (await staff.ReadReportAsync(report)).Decisions.Count.ShouldBe(1);
    }

    [Fact]
    public async Task The_pictures_of_a_hole_stay_as_long_as_the_hole()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var file = new SampleFile();
        await file.SendAsync(phone);
        app.Clock.Move(TimeSpan.FromHours(2));
        var report = await TakeNewAsync(app, phone, staff, file.Id);
        await staff.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole);
        (await ReadProofAsync(app, file)).ShouldBe(report);

        var other = Guid.CreateVersion7();
        await FollowAsync(app, new HoleStateChanged(report, 3, Active: false, MergedInto: other));
        (await ReadProofAsync(app, file)).ShouldBe(other);
        await FollowAsync(app, new HoleStateChanged(report, 2, Active: true, MergedInto: null));
        (await ReadProofAsync(app, file)).ShouldBe(other);
        await FollowAsync(app, new HoleStateChanged(other, 1, Active: false, MergedInto: null));
        (await ReadProofAsync(app, file)).ShouldBeNull();
        await FollowAsync(app, new HoleStateChanged(report, 4, Active: true, MergedInto: null));
        (await ReadProofAsync(app, file)).ShouldBe(report);

        await staff.UndoAsync(report, 1);
        (await ReadProofAsync(app, file)).ShouldBeNull();
        await FollowAsync(app, new HoleStateChanged(Guid.NewGuid(), 1, Active: true, MergedInto: null));
    }

    private static Task FollowAsync(EvidenceApp app, HoleStateChanged change) =>
        new HoleStateConsumer(app.Services.GetRequiredService<IServiceScopeFactory>()).HandleAsync(change, Token);

    private static Task<Guid?> ReadProofAsync(EvidenceApp app, SampleFile file) => app.UseAsync(async services =>
        (await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token))!.ProvesHoleId);

    private static async Task<Guid> TakeNewAsync(EvidenceApp app, HttpClient phone, HttpClient staff, params Guid[] files)
    {
        await app.SetAsync(EvidenceSettings.FileWaitMinutes, "0");
        await app.SetAsync(EvidenceSettings.SecondLookPercent, "0");
        var report = await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow(), files))).ReadAsync<ReportView>();
        (await staff.TakeAsync()).Item!.Report.Id.ShouldBe(report.Id);
        return report.Id;
    }
}
