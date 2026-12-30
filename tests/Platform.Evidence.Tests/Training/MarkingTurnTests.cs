using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Platform.Dangers;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Running;

namespace Platform.Evidence.Tests.Training;

public sealed class MarkingTurnTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Many_people_at_once_never_get_the_same_picture()
    {
        await using var app = new EvidenceApp(containers);
        app.SignIn(out var sender, Permissions.MarkPictures).Dispose();
        var people = Enumerable.Range(0, 6).Select(_ => app.SignIn(out Guid _, Permissions.MarkPictures)).ToArray();

        for (var number = 0; number < people.Length - 1; number++)
        {
            await app.AddPictureAsync(sender);
        }

        var turns = await Task.WhenAll(people.Select(person => person.TakePictureAsync()));

        turns.Select(turn => turn.Picture?.Id).OfType<Guid>().ShouldBeUnique();
        turns.Count(turn => turn.Picture is not null).ShouldBe(people.Length - 1);
    }

    [Fact]
    public async Task A_picture_stays_with_a_person_until_the_time_is_over()
    {
        await using var app = new EvidenceApp(containers);
        using var first = app.SignIn(out var sender, Permissions.MarkPictures);
        using var second = app.SignIn(out _, Permissions.MarkPictures);
        var id = await app.AddPictureAsync(sender);

        (await first.TakePictureAsync()).Picture!.Id.ShouldBe(id);
        (await first.TakePictureAsync()).Picture!.Id.ShouldBe(id);
        (await second.TakePictureAsync()).ShouldBe(new MarkingTurn(null, null, 0));
        app.Clock.Move(TimeSpan.FromMinutes(6));
        (await first.KeepPictureAsync(id)).EnsureSuccessStatusCode();
        (await second.KeepPictureAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        app.Clock.Move(TimeSpan.FromMinutes(6));
        (await second.TakePictureAsync()).Picture.ShouldBeNull();

        app.Clock.Move(TimeSpan.FromMinutes(5));
        (await second.TakePictureAsync()).Picture!.Id.ShouldBe(id);
        (await first.MarkAsync(TrainingSamples.Marks(id))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await first.GivePictureBackAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.GivePictureBackAsync(id)).EnsureSuccessStatusCode();
        (await first.TakePictureAsync()).Picture!.Id.ShouldBe(id);
    }

    [Fact]
    public async Task Marks_sent_twice_count_once_and_free_the_next_picture()
    {
        await using var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondMarksPercent, "0");
        using var staff = app.SignIn(out var sender, Permissions.MarkPictures);
        var first = await app.AddPictureAsync(sender);
        var second = await app.AddPictureAsync(sender);
        (await staff.TakePictureAsync()).Waiting.ShouldBe(2);

        (await staff.MarkAsync(TrainingSamples.Marks(first))).EnsureSuccessStatusCode();
        (await staff.MarkAsync(TrainingSamples.Marks(first))).EnsureSuccessStatusCode();
        (await staff.MarkAsync(TrainingSamples.Marks(first) with { Light = "night" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var next = await staff.TakePictureAsync();
        (next.Picture!.Id, next.Waiting).ShouldBe((second, 1));
    }

    [Fact]
    public async Task Hidden_gone_and_border_pictures_are_not_given()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var sender, Permissions.MarkPictures);
        var hidden = await app.AddPictureAsync(sender);
        var gone = await app.AddPictureAsync(sender);
        var grid = app.Services.GetRequiredService<RoadGrid>();
        var border = Enumerable.Range(0, 400).Select(step => new Place(23.70001, 90.3 + (step * 0.0005)))
            .First(place => RoadSquare.SideOf(
                [.. grid.SquaresNear(place).Select(key => RoadSquare.Choose(key, new SideShares(20, 15)))]) == RoadSide.Border);
        await app.AddPictureAsync(sender, border);
        await ChangeAsync(app, hidden, upload => upload.Hide(app.Clock.GetUtcNow()));
        await ChangeAsync(app, gone, upload => upload.Delete(app.Clock.GetUtcNow()));

        (await staff.TakePictureAsync()).ShouldBe(new MarkingTurn(null, null, 0));
    }

    [Fact]
    public async Task Only_the_holder_opens_the_picture()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var sender, Permissions.MarkPictures);
        using var reviewer = app.SignIn(out _, Permissions.ReviewReports);
        var id = await app.AddPictureAsync(sender);
        await KeepContentAsync(app, id);

        (await staff.OpenPictureAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await staff.OpenPictureAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await reviewer.OpenPictureAsync(id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await staff.TakePictureAsync();

        var opened = await staff.OpenPictureAsync(id);
        opened.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await opened.Content.ReadAsByteArrayAsync(Token)).ShouldBe([1, 2, 3]);
    }

    private static Task ChangeAsync(EvidenceApp app, Guid id, Action<Upload> change) => app.UseAsync(async services =>
    {
        change((await services.GetRequiredService<IUploadStore>().FindAsync(new UploadId(id), Token))!);
        return await services.GetRequiredService<EvidenceContext>().SaveChangesAsync(Token);
    });

    private static Task KeepContentAsync(EvidenceApp app, Guid id) =>
        app.Services.GetRequiredService<Amazon.S3.IAmazonS3>().PutObjectAsync(
            new Amazon.S3.Model.PutObjectRequest
            {
                BucketName = "checked",
                Key = id.ToString(),
                InputStream = new MemoryStream([1, 2, 3]),
                ContentType = "image/jpeg",
            },
            Token);
}
