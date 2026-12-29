using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Infrastructure.Misuse;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Misuse;

public sealed class StepReviewTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Another_team_member_decides_and_the_rider_sees_the_answer()
    {
        await using var app = new EvidenceApp(containers);
        using var giver = app.SignIn(out _, Permissions.ManageRiders);
        using var other = app.SignIn(out var otherId, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        var block = await (await giver.StepAsync(rider, StepKind.Block, serious: true)).ReadAsync<StepView>();
        (await (await other.AnswerAsync(block.Id, lift: true)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.NotAsked]);
        (await other.ReadReviewsAsync()).ShouldBeEmpty();

        (await (await phone.AskAsync(block.Id)).ReadAsync<OwnStep>()).AskedAt.ShouldNotBeNull();
        (await (await phone.AskAsync(block.Id)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.AskedBefore]);
        (await giver.ReadReviewsAsync()).ShouldHaveSingleItem().MayDecide.ShouldBeFalse();
        (await (await giver.AnswerAsync(block.Id, lift: false)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.SamePerson]);
        var asked = (await other.ReadReviewsAsync()).ShouldHaveSingleItem();
        (asked.MayDecide, asked.Step.Question).ShouldBe((true, "It was not me"));

        var answered = await (await other.AnswerAsync(block.Id, lift: true)).ReadAsync<StepView>();
        (answered.InForce, answered.RepliedBy, answered.LiftedBy).ShouldBe((false, otherId, otherId));
        (await (await other.AnswerAsync(block.Id, lift: true)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.NotAsked]);
        var own = (await phone.ReadOwnStepsAsync()).ShouldHaveSingleItem();
        (own.Lifted, own.Reply).ShouldBe((true, "Looked again"));
        (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
        app.Clock.Move(TimeSpan.FromDays(30));
        (await phone.ReadOwnStepsAsync()).ShouldBeEmpty();

        app.ReadAbout(rider)
            .Where(sent => sent.Name.EndsWith("RiderBlockChanged", StringComparison.Ordinal))
            .Select(sent => JsonDocument.Parse(sent.Body).RootElement.GetProperty("blocked").GetBoolean())
            .ShouldBe([true, false]);
    }

    [Fact]
    public async Task A_kept_step_goes_on_and_is_not_asked_about_twice()
    {
        await using var app = new EvidenceApp(containers);
        using var giver = app.SignIn(out _, Permissions.ManageRiders);
        using var other = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        var step = await (await giver.StepAsync(rider, StepKind.Suspension, serious: true)).ReadAsync<StepView>();
        await phone.AskAsync(step.Id);
        await (await other.AnswerAsync(step.Id, lift: false)).ReadAsync<StepView>();
        (await other.ReadReviewsAsync()).ShouldBeEmpty();
        var own = (await phone.ReadOwnStepsAsync()).ShouldHaveSingleItem();
        (own.Lifted, own.Reply).ShouldBe((false, "Looked again"));
        (await (await phone.AskAsync(step.Id)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.AskedBefore]);
    }

    [Fact]
    public async Task Only_the_rider_can_ask_and_only_while_the_step_lasts()
    {
        await using var app = new EvidenceApp(containers);
        using var giver = app.SignIn(out _, Permissions.ManageRiders);
        using var other = app.SignIn(out _, Permissions.ManageRiders);
        using var phone = app.SignIn(out var rider);
        var step = await (await giver.StepAsync(rider, StepKind.Suspension, hours: 1, serious: true)).ReadAsync<StepView>();
        (await (await other.AskAsync(step.Id)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Unknown]);
        (await phone.AskAsync(step.Id, new string('a', MisuseStep.LongestQuestion + 1))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await phone.AskAsync(step.Id, " ")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        app.Clock.Move(TimeSpan.FromHours(1));
        (await (await phone.AskAsync(step.Id)).ReadCodesAsync()).ShouldBe([MisuseErrorCodes.Over]);
    }

    [Fact]
    public async Task A_block_goes_with_the_number_to_a_new_account()
    {
        await using var app = new EvidenceApp(containers);
        using var giver = app.SignIn(out _, Permissions.ManageRiders);
        using var again = app.SignIn(out var next);
        using var honest = app.SignIn(out var free);
        var rider = Guid.NewGuid();
        await giver.StepAsync(rider, StepKind.Block, serious: true);
        await app.LeaveAsync(rider);

        await CarryAsync(app, rider, next);
        await CarryAsync(app, rider, next);
        await CarryAsync(app, Guid.NewGuid(), free);
        (await (await again.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).ReadCodesAsync())
            .ShouldBe([MisuseErrorCodes.Blocked]);
        var carried = (await giver.ReadStepsAsync(next)).Steps.ShouldHaveSingleItem();
        (carried.Reason, carried.EndsAt).ShouldBe(("False holes", null));
        (await honest.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow()))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task CarryAsync(EvidenceApp app, Guid from, Guid to) =>
        new BlockedContactConsumer(app.Services.GetRequiredService<IServiceScopeFactory>())
            .HandleAsync(new BlockedContactUsed(to, from), Token);
}
