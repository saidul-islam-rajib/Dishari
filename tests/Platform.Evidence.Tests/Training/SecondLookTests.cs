using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

public sealed class SecondLookTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_second_person_marks_without_seeing_the_first_marks()
    {
        await using var app = await StartAsync();
        using var first = app.SignIn(out var sender, Permissions.MarkPictures);
        using var second = app.SignIn(out _, Permissions.MarkPictures);
        var id = await app.AddPictureAsync(sender);
        await first.TakePictureAsync();
        await first.MarkAsync(TrainingSamples.Marks(id));

        (await first.TakePictureAsync()).ShouldBe(new MarkingTurn(null, null, 0));
        var turn = await second.TakePictureAsync();
        (turn.Picture!.Id, turn.Picture.State, turn.Picture.Marking).ShouldBe((id, TrainingState.Waiting, null));
        (await second.MarkAsync(TrainingSamples.Marks(id))).EnsureSuccessStatusCode();

        (await FindAsync(app, id)).State.ShouldBe(TrainingState.Marked);
        (await second.TakePictureAsync()).Picture.ShouldBeNull();
    }

    [Fact]
    public async Task A_disagreement_ends_with_one_decision()
    {
        await using var app = await StartAsync();
        using var first = app.SignIn(out var sender, Permissions.MarkPictures);
        using var second = app.SignIn(out _, Permissions.MarkPictures);
        using var owner = app.SignIn(out var settler, Permissions.SettleMarks);
        var id = await app.AddPictureAsync(sender);
        await first.TakePictureAsync();
        await first.MarkAsync(TrainingSamples.Marks(id));
        (await owner.OpenDisputedAsync(id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await second.TakePictureAsync();
        await second.MarkAsync(TrainingSamples.Marks(id) with { Boxes = [] });

        var open = (await ReadAsync(owner)).Items.ShouldHaveSingleItem();
        (open.First.Boxes.Count, open.Second.Boxes.Count).ShouldBe((1, 0));
        (await first.GetAsync("/admin/training/disagreements", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var decision = new SettleMarks { Id = id, Boxes = open.First.Boxes, Light = "day", Weather = "dry", Reason = "Clear edge" };
        (await SettleAsync(first, decision)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SettleAsync(owner, decision with { Light = "moon" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SettleAsync(owner, decision with { Reason = " " })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SettleAsync(owner, decision with { Id = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await SettleAsync(owner, decision)).EnsureSuccessStatusCode();
        (await SettleAsync(owner, decision)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var picture = await FindAsync(app, id);
        (picture.State, picture.SettledBy).ShouldBe((TrainingState.Marked, settler));
        (await ReadAsync(owner)).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Disagreements_come_oldest_first_in_pages()
    {
        await using var app = await StartAsync();
        using var first = app.SignIn(out var sender, Permissions.MarkPictures);
        using var second = app.SignIn(out _, Permissions.MarkPictures);
        using var owner = app.SignIn(out _, Permissions.SettleMarks);
        List<Guid> ids = [];

        for (var number = 0; number < 3; number++)
        {
            var id = await app.AddPictureAsync(sender);
            ids.Add(id);
            await first.TakePictureAsync();
            await first.MarkAsync(TrainingSamples.Marks(id));
            await second.TakePictureAsync();
            await second.MarkAsync(new MarkPicture { Id = id, Answer = MarkingAnswer.CantTell });
        }

        (await ReadAsync(owner, "?size=2")).Items.Select(item => item.Picture.Id).ShouldBe(ids.Take(2));
        (await ReadAsync(owner, $"?size=2&after={ids[1]}")).Items.Select(item => item.Picture.Id).ShouldBe(ids.Skip(2));
    }

    private static Task<HttpResponseMessage> SettleAsync(HttpClient staff, SettleMarks marks) =>
        staff.PostAsJsonAsync("/admin/training/settle", marks, Responses.Format, Token);

    private static async Task<Page<Disagreement>> ReadAsync(HttpClient staff, string query = "") =>
        await (await staff.GetAsync($"/admin/training/disagreements{query}", Token)).ReadAsync<Page<Disagreement>>();

    private static async Task<TrainingPicture> FindAsync(EvidenceApp app, Guid id) => (await app.UseAsync(services =>
        services.GetRequiredService<ITrainingStore>().FindAsync(new TrainingPictureId(id), Token)))!;

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondMarksPercent, "100");
        return app;
    }
}
