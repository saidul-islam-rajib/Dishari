using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Reviews;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Reports;

public sealed class ReviewQueueTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Many_reviewers_at_once_never_get_the_same_report()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        var sent = new List<Guid>();

        for (var count = 0; count < 6; count++)
        {
            sent.Add(await SendAsync(app, phone));
        }

        var staff = Enumerable.Range(0, 8).Select(_ => app.SignIn(out var _, Permissions.ReviewReports)).ToArray();
        var turns = await Task.WhenAll(staff.Select(reviewer => reviewer.TakeAsync()));

        var taken = turns.Where(turn => turn.Item is not null).Select(turn => turn.Item!.Report.Id).ToArray();
        taken.ShouldBe(sent, ignoreOrder: true);

        foreach (var reviewer in staff)
        {
            reviewer.Dispose();
        }
    }

    [Fact]
    public async Task The_oldest_report_comes_first_and_the_same_person_keeps_it()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var first = await SendAsync(app, phone);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await SendAsync(app, phone);

        var turn = await staff.TakeAsync();
        (turn.Item!.Report.Id, turn.Waiting).ShouldBe((first, 2));
        (await staff.TakeAsync()).Item!.Report.Id.ShouldBe(first);
        (await Task.WhenAll(staff.TakeAsync(), staff.TakeAsync())).ShouldAllBe(again => again.Item!.Report.Id == first);
    }

    [Fact]
    public async Task A_report_goes_to_the_next_person_when_the_reviewer_leaves()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        using var other = app.SignIn(out _, Permissions.ReviewReports);
        await app.SetAsync(EvidenceSettings.HoldMinutes, "10");
        var report = await SendAsync(app, phone);
        await staff.TakeAsync();

        app.Clock.Move(TimeSpan.FromMinutes(9));
        (await other.TakeAsync()).Item.ShouldBeNull();
        (await (await staff.KeepAsync(report)).ReadAsync<ReviewItem>()).HeldUntil
            .ShouldBe(app.Clock.GetUtcNow().AddMinutes(10), TimeSpan.FromSeconds(30));

        app.Clock.Move(TimeSpan.FromMinutes(9));
        (await other.TakeAsync()).Item.ShouldBeNull();

        app.Clock.Move(TimeSpan.FromMinutes(1));
        (await other.TakeAsync()).Item!.Report.Id.ShouldBe(report);
        (await (await staff.KeepAsync(report)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.NotHeld]);
        (await (await staff.GiveBackAsync(report)).ReadCodesAsync()).ShouldBe([ReviewErrorCodes.NotHeld]);
        (await staff.TakeAsync()).Item.ShouldBeNull();
    }

    [Fact]
    public async Task A_report_that_is_given_back_is_free_at_once()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = app.SignIn(out _);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        using var other = app.SignIn(out _, Permissions.ReviewReports);
        var report = await SendAsync(app, phone);
        await staff.TakeAsync();

        (await staff.GiveBackAsync(report)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await other.TakeAsync()).Item!.Report.Id.ShouldBe(report);
        (await (await staff.GiveBackAsync(Guid.NewGuid())).ReadCodesAsync()).ShouldBe([ReportErrorCodes.Unknown]);
    }

    [Fact]
    public async Task Nobody_reviews_their_own_report()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        await SendAsync(app, staff);

        (await staff.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));
    }

    [Fact]
    public async Task A_report_waits_for_its_files_but_not_forever()
    {
        await using var app = new EvidenceApp(containers);
        using var phone = await app.SignInAsync();
        using var staff = app.SignIn(out _, Permissions.ReviewReports);
        var file = new SampleFile();
        await SendAsync(app, phone, file.Id);
        (await staff.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));

        await file.SendAsync(phone);
        (await staff.TakeAsync()).ShouldBe(new ReviewTurn(null, 0));

        await app.UseAsync(async services =>
        {
            var upload = await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(file.Id), Token);
            upload!.Accept(new CheckedCopy("image/jpeg", 3, "test"));
            return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
        });
        var item = (await staff.TakeAsync()).Item!;
        item.Report.Files.ShouldHaveSingleItem().State.ShouldBe(UploadState.Checked);
        await staff.GiveBackAsync(item.Report.Id);

        app.Clock.Move(TimeSpan.FromSeconds(1));
        var late = await SendAsync(app, phone, Guid.NewGuid());
        using var other = app.SignIn(out _, Permissions.ReviewReports);
        await staff.TakeAsync();
        (await other.TakeAsync()).Item.ShouldBeNull();
        app.Clock.Move(TimeSpan.FromHours(1));
        await staff.TakeAsync();
        (await other.TakeAsync()).Item!.Report.Id.ShouldBe(late);
    }

    [Fact]
    public async Task Only_reviewers_see_the_queue()
    {
        await using var app = new EvidenceApp(containers);
        using var person = app.SignIn(out _);
        (await person.KeepAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await person.GiveBackAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> SendAsync(EvidenceApp app, HttpClient phone, params Guid[] files) =>
        (await (await phone.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow(), files))).ReadAsync<ReportView>()).Id;
}
