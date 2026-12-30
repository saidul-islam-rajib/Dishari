using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

public sealed class TrainingSetTests(Containers containers)
{
    private const string Sets = "/admin/training/sets";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_set_keeps_its_number_and_its_marks_and_can_be_downloaded()
    {
        await using var app = await StartAsync();
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        var hole = await MarkAsync(app, owner, account);
        var empty = await MarkAsync(app, owner, account, marks => marks with { Boxes = null, Light = "night", Hindrances = ["glare"] });
        await MarkAsync(app, owner, account, marks => new MarkPicture { Id = marks.Id, Answer = MarkingAnswer.CantTell });
        await app.AddPictureAsync(account);

        var first = await MakeAsync(owner);
        (first.Number, first.Left).ShouldBe((1, 2));
        first.Counts.Pictures.ShouldBe(new SideCount("pictures", 2, 0, 0));
        first.Counts.Empty.Learning.ShouldBe(1);
        first.Counts.Types.Single(type => type.Name == "pothole").Learning.ShouldBe(1);
        first.Counts.Lights.Single(light => light.Name == "night").Learning.ShouldBe(1);
        first.Counts.Hindrances.Single(hindrance => hindrance.Name == "glare").Learning.ShouldBe(1);
        first.Rare.ShouldContain("pothole");

        await MarkAsync(app, owner, account);
        (await MakeAsync(owner)).Number.ShouldBe(2);

        var (facts, pictures) = await DownloadAsync(owner, 1);
        facts.Number.ShouldBe(1);
        facts.Names.Dangers.ShouldContain("pothole");
        facts.Pictures.Select(picture => picture.File).ShouldBe(["pictures/" + hole, "pictures/" + empty], ignoreOrder: true);
        facts.Pictures.Single(picture => picture.File.EndsWith(hole.ToString(), StringComparison.Ordinal))
            .Boxes.ShouldBe([new MarkedBox("pothole", 0.4, 0.5, 0.2, 0.1)]);
        pictures.Values.ShouldAllBe(content => content.SequenceEqual(new byte[] { 1, 2, 3 }));
        pictures.Keys.ShouldBe(facts.Pictures.Select(picture => picture.File), ignoreOrder: true);
    }

    [Fact]
    public async Task An_empty_set_and_the_same_set_twice_are_refused()
    {
        await using var app = await StartAsync();
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        await ShouldFailAsync(await SendAsync(owner), HttpStatusCode.Conflict, TrainingErrorCodes.EmptySet);
        await app.AddPictureAsync(account);
        await ShouldFailAsync(await SendAsync(owner), HttpStatusCode.Conflict, TrainingErrorCodes.EmptySet);
        await MarkAsync(app, owner, account);
        var answers = await Task.WhenAll(SendAsync(owner), SendAsync(owner), SendAsync(owner));
        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        await ShouldFailAsync(
            answers.First(answer => !answer.IsSuccessStatusCode), HttpStatusCode.Conflict, TrainingErrorCodes.SameSet);
    }

    [Fact]
    public async Task A_picture_leaves_its_sets_with_its_sender_and_stays_out_while_it_is_hidden_or_lost()
    {
        await using var app = await StartAsync();
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        using var other = app.SignIn(out var leaving, Permissions.MarkPictures);
        var kept = await MarkAsync(app, owner, account);
        var hidden = await MarkAsync(app, owner, account);
        var lost = await MarkAsync(app, owner, account, withContent: false);
        await MarkAsync(app, owner, leaving);
        (await MakeAsync(owner)).Left.ShouldBe(4);

        await app.LeaveAsync(leaving);
        await app.ChangeAsync(hidden, upload => upload.Hide(app.Clock.GetUtcNow()));

        var set = (await ListAsync(owner, Sets)).Items.Single();
        (set.Left, set.Counts.Pictures.Learning).ShouldBe((3, 4));
        var (facts, _) = await DownloadAsync(owner, 1);
        facts.Pictures.Single().File.ShouldBe("pictures/" + kept);
        await app.ChangeAsync(kept, upload => upload.Hide(app.Clock.GetUtcNow()));
        await app.ChangeAsync(lost, upload => upload.Hide(app.Clock.GetUtcNow()));
        await ShouldFailAsync(await AskAsync(owner, 1), HttpStatusCode.Conflict, TrainingErrorCodes.EmptySet);
    }

    [Fact]
    public async Task Sets_are_listed_from_the_newest_and_only_for_the_right_people()
    {
        await using var app = await StartAsync();
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        using var marker = await app.SignInAsync(Permissions.MarkPictures);

        for (var count = 0; count < 3; count++)
        {
            await MarkAsync(app, owner, account);
            await MakeAsync(owner);
        }

        var newest = await ListAsync(owner, Sets + "?size=2");
        newest.Items.Select(set => set.Number).ShouldBe([3, 2]);
        newest.HasMore.ShouldBeTrue();
        (await ListAsync(owner, Sets + "?size=2&before=2")).Items.Single().Number.ShouldBe(1);

        (await marker.GetAsync(Sets, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(marker)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AskAsync(marker, 1)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await ShouldFailAsync(await AskAsync(owner, 4), HttpStatusCode.NotFound, TrainingErrorCodes.UnknownSet);
        await ShouldFailAsync(await SendAsync(owner, " "), HttpStatusCode.BadRequest, RequestErrorCodes.Required);
    }

    [Theory]
    [InlineData(3, 3, 3, 3, false)]
    [InlineData(3, 3, 2, 3, true)]
    [InlineData(0, 9, 9, 1, true)]
    public void A_type_is_rare_when_one_side_has_too_few(int learning, int tuning, int hidden, int fewest, bool rare) =>
        new SideCount("pothole", learning, tuning, hidden).IsRare(fewest).ShouldBe(rare);

    private async Task<EvidenceApp> StartAsync()
    {
        var app = new EvidenceApp(containers);
        await app.SetAsync(EvidenceSettings.SecondMarksPercent, "0");
        await app.SetAsync(EvidenceSettings.HiddenPercent, "0");
        await app.SetAsync(EvidenceSettings.TuningPercent, "0");
        return app;
    }

    private static async Task<Guid> MarkAsync(
        EvidenceApp app, HttpClient marker, Guid sender, Func<MarkPicture, MarkPicture>? change = null, bool withContent = true)
    {
        await app.AddPictureAsync(sender);
        var id = (await marker.TakePictureAsync()).Picture!.Id;

        if (withContent)
        {
            await app.KeepContentAsync(id);
        }

        var marks = TrainingSamples.Marks(id);
        (await marker.MarkAsync(change is null ? marks : change(marks))).StatusCode.ShouldBe(HttpStatusCode.OK);
        return id;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient owner, string reason = "First training") =>
        owner.PostAsJsonAsync(Sets, new MakeTrainingSet(reason), Token);

    private static async Task<TrainingSetView> MakeAsync(HttpClient owner) =>
        await (await SendAsync(owner)).ReadAsync<TrainingSetView>();

    private static async Task<Page<TrainingSetView>> ListAsync(HttpClient owner, string path) =>
        await (await owner.GetAsync(path, Token)).ReadAsync<Page<TrainingSetView>>();

    private static Task<HttpResponseMessage> AskAsync(HttpClient owner, int number) =>
        owner.PostAsJsonAsync(Sets + "/download", new DownloadTrainingSet(number, "Train at home"), Token);

    private static async Task<(PackedSet Facts, Dictionary<string, byte[]> Pictures)> DownloadAsync(HttpClient owner, int number)
    {
        var answer = await AskAsync(owner, number);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        answer.Content.Headers.ContentType!.MediaType.ShouldBe(SetPackage.Kind);
        using var zip = new ZipArchive(await answer.Content.ReadAsStreamAsync(Token));
        var contents = new Dictionary<string, byte[]>();

        foreach (var entry in zip.Entries)
        {
            await using var stream = await entry.OpenAsync(Token);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, Token);
            contents[entry.FullName] = memory.ToArray();
        }

        contents.Remove(SetPackage.Facts, out var facts);
        return (JsonSerializer.Deserialize<PackedSet>(facts, _format)!, contents);
    }

    private static async Task ShouldFailAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        (await response.ReadCodesAsync()).ShouldContain(code);
    }
}
