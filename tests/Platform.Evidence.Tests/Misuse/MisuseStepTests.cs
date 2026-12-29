using System.Net;
using Platform.Accounts.Contracts.Events;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Misuse;

public sealed class MisuseStepTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_steps_come_one_after_another()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var by, Permissions.ManageRiders);
        var rider = Guid.NewGuid();
        (await staff.ReadStepsAsync(rider)).Next.ShouldBe(StepKind.Warning);

        foreach (var kind in Enum.GetValues<StepKind>())
        {
            foreach (var later in Enum.GetValues<StepKind>().Where(other => other > kind))
            {
                (await (await staff.StepAsync(rider, later)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.TooSoon]);
            }

            var given = await (await staff.StepAsync(rider, kind)).ReadAsync<StepView>();
            (given.Kind, given.GivenBy, given.InForce, given.Reason).ShouldBe((kind, by, true, "False holes"));
        }

        var list = await staff.ReadStepsAsync(rider);
        list.Steps.Select(step => step.Kind).ShouldBe(
            [StepKind.Block, StepKind.Suspension, StepKind.UploadLimit, StepKind.Warning], ignoreOrder: true);
        list.Steps.Single(step => step.Kind == StepKind.Block).EndsAt.ShouldBeNull();
        (await (await staff.StepAsync(rider, StepKind.Warning)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.AlreadyBlocked]);
    }

    [Fact]
    public async Task Very_serious_misuse_is_blocked_at_once_and_stops_everything_that_is_sent()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await app.LearnAsync(new AgeChanged(rider, null, HasGuardian: false, 1));
        var half = new SampleFile();
        await (await half.StartAsync(phone)).ReadAsync<UploadView>();
        await (await staff.StepAsync(rider, StepKind.Block, serious: true)).ReadAsync<StepView>();

        (await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).ReadCodesAsync())
            .ShouldBe([MisuseErrorCodes.Blocked]);
        (await (await new SampleFile().StartAsync(phone)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Blocked]);
        (await (await half.SendPartAsync(phone, 1)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Blocked]);
        app.Clock.Move(TimeSpan.FromDays(400));
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_suspension_of_an_hour_starts_and_ends_by_itself()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await (await staff.StepAsync(rider, StepKind.Suspension, hours: 1, serious: true)).ReadAsync<StepView>();

        var refused = await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()));
        refused.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await refused.Content.ReadAsStringAsync(Token)).ShouldContain("\"hours\":1");
        var own = (await phone.ReadOwnStepsAsync()).ShouldHaveSingleItem();
        (own.Kind, own.Reason).ShouldBe((StepKind.Suspension, "False holes"));

        app.Clock.Move(TimeSpan.FromHours(1));
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await phone.ReadOwnStepsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Uploads_alone_can_be_suspended()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await app.LearnAsync(new AgeChanged(rider, null, HasGuardian: false, 1));
        var given = await (await staff.StepAsync(rider, StepKind.Suspension, serious: true, scope: StepScope.Uploads))
            .ReadAsync<StepView>();
        given.EndsAt.ShouldBe(given.GivenAt.AddDays(7));

        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await new SampleFile().StartAsync(phone)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Suspended]);
        app.Clock.Move(TimeSpan.FromDays(7));
        await (await new SampleFile().StartAsync(phone)).ReadAsync<UploadView>();
    }

    [Fact]
    public async Task An_upload_limit_counts_pictures_and_videos_together()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await app.LearnAsync(new AgeChanged(rider, null, HasGuardian: false, 1));
        await staff.StepAsync(rider, StepKind.UploadLimit, serious: true);
        await (await new SampleFile().StartAsync(phone)).ReadAsync<UploadView>();
        await (await new SampleFile(contentType: "video/mp4").StartAsync(phone)).ReadAsync<UploadView>();
        (await (await new SampleFile().StartAsync(phone)).ReadCodesAsync()).ShouldBe([UploadErrorCodes.TooMany]);

        await app.SetAsync(EvidenceSettings.LimitedUploads, "3");
        await (await new SampleFile().StartAsync(phone)).ReadAsync<UploadView>();
    }

    [Fact]
    public async Task A_warning_stops_nothing_and_is_shown_for_a_time()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        await staff.StepAsync(rider, StepKind.Warning);
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await phone.GetStringAsync("/misuse", Token)).ShouldNotContain("givenBy");
        (await phone.ReadOwnStepsAsync()).ShouldHaveSingleItem();
        app.Clock.Move(TimeSpan.FromDays(30));
        (await phone.ReadOwnStepsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_lifted_or_forgotten_step_does_not_lead_to_the_next()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        var rider = Guid.NewGuid();
        var given = await (await staff.StepAsync(rider, StepKind.Warning)).ReadAsync<StepView>();
        (await staff.ReadStepsAsync(rider)).Next.ShouldBe(StepKind.UploadLimit);
        var lifted = await (await staff.LiftAsync(given.Id)).ReadAsync<StepView>();
        (lifted.InForce, lifted.LiftReason).ShouldBe((false, "A mistake"));
        (await (await staff.LiftAsync(given.Id)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Over]);
        (await (await staff.LiftAsync(Guid.NewGuid())).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Unknown]);
        (await staff.ReadStepsAsync(rider)).Next.ShouldBe(StepKind.Warning);

        await staff.StepAsync(rider, StepKind.Warning);
        app.Clock.Move(TimeSpan.FromDays(180));
        (await staff.ReadStepsAsync(rider)).Next.ShouldBe(StepKind.Warning);
    }

    [Fact]
    public async Task The_order_can_change()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.MisuseSteps, "Suspension, Nonsense, Block");
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        var rider = Guid.NewGuid();
        (await (await staff.StepAsync(rider, StepKind.Warning)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.NotUsed]);
        await (await staff.StepAsync(rider, StepKind.Suspension)).ReadAsync<StepView>();
        await (await staff.StepAsync(rider, StepKind.Block)).ReadAsync<StepView>();
        await app.SetAsync(EvidenceSettings.MisuseSteps, "");
        (await staff.ReadStepsAsync(rider)).Next.ShouldBeNull();
    }

    [Fact]
    public async Task A_step_needs_the_right_a_reason_and_another_account()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var own, Permissions.ManageRiders);
        using var other = app.SignIn(out _, Permissions.ReviewReports);
        var rider = Guid.NewGuid();
        (await other.StepAsync(rider, StepKind.Warning)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await staff.StepAsync(rider, StepKind.Warning, reason: " ")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await (await staff.StepAsync(rider, StepKind.Block, hours: 5, serious: true)).ReadCodesAsync())
            .ShouldBe([MisuseErrorCodes.LengthNotUsed]);
        (await staff.StepAsync(rider, StepKind.Suspension, hours: 0)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await (await staff.StepAsync(own, StepKind.Warning)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.OwnAccount]);
        (await staff.ReadStepsAsync(rider)).Steps.ShouldBeEmpty();
    }

    [Fact]
    public async Task Two_staff_at_once_make_one_block()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        var rider = Guid.NewGuid();
        var answers = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => staff.StepAsync(rider, StepKind.Block, serious: true)));
        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
    }

    [Fact]
    public async Task A_deleted_account_keeps_only_its_block()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ManageRiders);
        var rider = Guid.NewGuid();
        await staff.StepAsync(rider, StepKind.Warning);
        await staff.StepAsync(rider, StepKind.Block, serious: true);
        await app.LeaveAsync(rider);
        (await staff.ReadStepsAsync(rider)).Steps.ShouldHaveSingleItem().Kind.ShouldBe(StepKind.Block);
    }
}
