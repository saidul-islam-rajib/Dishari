using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Files;
using Platform.Evidence.Infrastructure.Training;
using Platform.Evidence.Tests.Files;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

public sealed class TrainingTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_marked_picture_keeps_its_marks_and_its_origin()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.MarkPictures);
        var id = await app.AddPictureAsync(account);
        await staff.TakePictureAsync();

        var marked = await (await staff.MarkAsync(TrainingSamples.Marks(id))).ReadAsync<TrainingPictureView>();

        (marked.State, marked.Origin).ShouldBe((TrainingState.Marked, PictureOrigin.Team));
        marked.Marking!.Boxes.ShouldBe([new MarkedBox("pothole", 0.4, 0.5, 0.2, 0.1)]);
        var kept = await FindAsync(app, id);
        (kept!.SenderId, kept.MarkerId).ShouldBe((account, account));
        kept.Marking!.IsSameAs(marked.Marking).ShouldBeTrue();
    }

    [Fact]
    public async Task A_picture_can_show_nothing_or_be_impossible_to_judge()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.MarkPictures);
        var empty = await app.AddPictureAsync(account);
        var hard = await app.AddPictureAsync(account);
        await staff.TakePictureAsync();

        (await (await staff.MarkAsync(TrainingSamples.Marks(empty) with { Boxes = null })).ReadAsync<TrainingPictureView>())
            .State.ShouldBe(TrainingState.Marked);
        await staff.TakePictureAsync();
        (await (await staff.MarkAsync(new MarkPicture { Id = hard, Answer = MarkingAnswer.CantTell })).ReadAsync<TrainingPictureView>())
            .State.ShouldBe(TrainingState.Unusable);
    }

    [Fact]
    public async Task Wrong_marks_an_unknown_picture_and_a_missing_right_are_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.MarkPictures);
        using var other = await app.SignInAsync(Permissions.ReviewReports);
        var id = await app.AddPictureAsync(account);
        await staff.TakePictureAsync();
        var good = TrainingSamples.Marks(id);

        (await other.MarkAsync(good)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await other.GetAsync("/admin/training/choices", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await staff.MarkAsync(good with { Id = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await staff.MarkAsync(good with { Light = "moon" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await staff.MarkAsync(good with { Boxes = [new MarkedBox("", 0, 0, 1, 1)] })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await FindAsync(app, id))!.State.ShouldBe(TrainingState.Waiting);
    }

    [Fact]
    public async Task A_picture_of_a_rider_teaches_only_when_the_setting_allows_it()
    {
        await using var app = new EvidenceApp(containers);
        using var rider = await app.SignInAsync();
        using var staff = await app.SignInAsync(Permissions.MarkPictures);
        var file = new SampleFile();
        await file.SendAsync(rider);
        (await staff.AddToTrainingAsync(file.Id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await rider.SendAsync(ReportSamples.Create(app.Clock.GetUtcNow(), file.Id))).EnsureSuccessStatusCode();
        (await staff.AddToTrainingAsync(file.Id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await app.CheckAsync(file, [1, 2, 3]);

        (await staff.AddToTrainingAsync(file.Id)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await app.SetAsync(EvidenceSettings.RiderPictures, "true");
        var added = await (await staff.AddToTrainingAsync(file.Id)).ReadAsync<TrainingPictureView>();
        (await staff.AddToTrainingAsync(file.Id)).EnsureSuccessStatusCode();

        (added.Id, added.Origin, added.State).ShouldBe((file.Id, PictureOrigin.Rider, TrainingState.Waiting));
    }

    [Fact]
    public async Task A_picture_that_teaches_is_kept_until_its_sender_leaves()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var account, Permissions.MarkPictures);
        await app.LearnAsync(new Accounts.Contracts.Events.AgeChanged(account, null, HasGuardian: false, 1));
        var kept = await app.AddPictureAsync(account);
        var other = await app.CutAsync(account);
        app.Clock.Move(TimeSpan.FromDays(400));

        await SweepAsync(app);
        (await StateOfAsync(app, kept)).ShouldBe(UploadState.Checked);
        (await StateOfAsync(app, other)).ShouldBe(UploadState.Deleted);

        await app.LeaveAsync(account);
        await SweepAsync(app);
        (await StateOfAsync(app, kept)).ShouldBe(UploadState.Deleted);
        (await FindAsync(app, kept)).ShouldBeNull();
    }

    [Fact]
    public async Task The_choices_name_every_danger_and_lookalike()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = await app.SignInAsync(Permissions.MarkPictures);

        var choices = await (await staff.GetAsync("/admin/training/choices", Token)).ReadAsync<MarkingChoices>();

        choices.Dangers.First(danger => danger.Key == "pothole").Texts["en"].Name.ShouldBe("Pothole");
        choices.Lookalikes.Select(choice => choice.Key)
            .ShouldBe(["shadow", "oil", "wet_patch", "tar", "leaves", "rubbish", "paint", "drain_cover"]);
        choices.Dangers.Concat(choices.Lookalikes).Select(choice => choice.Key).ShouldBeUnique();
    }

    [Fact]
    public void A_danger_that_does_not_exist_can_not_be_marked()
    {
        var file = TrainingFile.Read() with { Dangers = ["dragon"] };

        Should.Throw<InvalidOperationException>(() => file.ToChoices(new DangerTypeFile())).Message.ShouldContain("dragon");
    }

    private static Task<TrainingPicture?> FindAsync(EvidenceApp app, Guid id) => app.UseAsync(services =>
        services.GetRequiredService<ITrainingStore>().FindAsync(new TrainingPictureId(id), Token));

    private static Task<UploadState> StateOfAsync(EvidenceApp app, Guid id) => app.UseAsync(async services =>
        (await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(id), Token))!.State);

    private static Task SweepAsync(EvidenceApp app) =>
        app.Services.GetRequiredService<FileSweep>().SweepAsync(Token);
}
