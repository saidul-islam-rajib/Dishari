using System.Text.Json;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class SecondLookTests(Containers containers)
{
    [Fact]
    public async Task A_different_person_looks_again_without_seeing_the_first_decision()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        var report = await DecideNewAsync(app, phone, first, percent: 100, ReviewKind.Approve);

        (await first.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));
        var turn = await second.TakeAsync();
        (turn.Item!.Report.Id, turn.Item.Report.State, turn.Waiting).ShouldBe((report, ReportState.Waiting, 1));
        (await second.ReadReportAsync(report)).Report.State.ShouldBe(ReportState.Approved);
        (await (await second.DecideAsync(report, ReviewKind.Approve, ReportSamples.Hole)).ReadAsync<DecisionView>())
            .SecondLook.ShouldBeTrue();

        using var third = app.SignIn(out _, Permissions.ReviewReports);
        (await third.TakeAsync()).Item.ShouldBeNull();
        ReadDecided(app, report).ShouldBe([(1, true)]);
    }

    [Fact]
    public async Task No_sample_means_no_second_look()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        await DecideNewAsync(app, phone, first, percent: 0, ReviewKind.Approve);

        (await second.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));
    }

    [Theory]
    [InlineData(ReviewKind.Approve, ReviewKind.Reject, ReportState.Rejected, 2)]
    [InlineData(ReviewKind.Reject, ReviewKind.Approve, ReportState.Approved, 1)]
    [InlineData(ReviewKind.Reject, ReviewKind.Reject, ReportState.Rejected, 0)]
    [InlineData(ReviewKind.Approve, ReviewKind.CantTell, ReportState.Approved, 1)]
    public async Task The_second_decision_counts_unless_it_is_unclear(
        ReviewKind before, ReviewKind after, ReportState expected, int messages)
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        var report = await DecideNewAsync(app, phone, first, percent: 100, before);

        await second.TakeAsync();
        await second.DecideAsync(report, after, after == ReviewKind.Approve ? ReportSamples.Hole : null);

        (await second.ReadReportAsync(report)).Report.State.ShouldBe(expected);
        ReadDecided(app, report).Length.ShouldBe(messages);
        (await second.TakeAsync()).Item.ShouldBeNull();
    }

    [Fact]
    public async Task An_undone_decision_needs_no_second_look_and_waits_again()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        var report = await DecideNewAsync(app, phone, first, percent: 100, ReviewKind.Approve);
        await second.TakeAsync();

        await first.UndoAsync(report, 1);

        (await (await second.DecideAsync(report, ReviewKind.Reject)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.NotHeld]);
        (await first.TakeAsync()).Item!.Report.Id.ShouldBe(report);
        ReadDecided(app, report).ShouldBe([(1, true), (2, false)]);
    }

    [Fact]
    public async Task An_undone_second_look_takes_the_warning_back_until_someone_decides()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var first = app.SignIn(out _, Permissions.ReviewReports);
        using var second = app.SignIn(out _, Permissions.ReviewReports);
        var report = await DecideNewAsync(app, phone, first, percent: 100, ReviewKind.Approve);
        await second.TakeAsync();
        await second.DecideAsync(report, ReviewKind.CantTell);

        await second.UndoAsync(report, 2);

        (await second.ReadReportAsync(report)).Report.State.ShouldBe(ReportState.Waiting);
        ReadDecided(app, report).ShouldBe([(1, true), (3, false)]);
        (await second.TakeAsync()).Item!.Report.Id.ShouldBe(report);
    }

    private static async Task<Guid> DecideNewAsync(
        EvidenceApp app, HttpClient phone, HttpClient staff, int percent, ReviewKind kind)
    {
        await app.SetAsync(EvidenceSettings.SecondLookPercent, $"{percent}");
        var report = await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).ReadAsync<ReportView>();
        await staff.TakeAsync();
        await (await staff.DecideAsync(report.Id, kind, kind == ReviewKind.Approve ? ReportSamples.Hole : null)).ReadAsync<DecisionView>();
        return report.Id;
    }

    private static (int Number, bool Approved)[] ReadDecided(EvidenceApp app, Guid report) =>
    [
        .. app.ReadAbout(report)
            .Select(sent => JsonDocument.Parse(sent.Body).RootElement)
            .Select(body => (body.GetProperty("number").GetInt32(), body.GetProperty("approved").GetBoolean())),
    ];
}
