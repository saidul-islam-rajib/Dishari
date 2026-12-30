using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Infrastructure.Training;
using Platform.Evidence.Tests.Running;
using Platform.Testing;

namespace Platform.Evidence.Tests.Training;

public sealed class PictureGuideTests(Containers containers)
{
    private const string Path = "/admin/training/guide";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_name_is_explained_and_the_official_words_have_a_source()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out _, Permissions.MarkPictures);
        using var other = app.SignIn(out _, Permissions.ReviewReports);

        var (guide, examples) = await ReadAsync(staff);
        examples.ShouldBeEmpty();
        guide.Kinds.Select(kind => kind.Group).Distinct().ShouldBe([GuideGroup.Danger, GuideGroup.Lookalike, GuideGroup.Ignored]);
        guide.Kinds.ShouldAllBe(kind => kind.Names["en"].Name.Length > 0 && kind.Texts["en"].About.Length > 0);
        guide.Kinds.Single(kind => kind.Key == "pothole").Word.ShouldBe(new OfficialWord("rhd", "Pothole"));
        guide.Kinds.Single(kind => kind.Key == "shadow").Word.ShouldBeNull();
        guide.Sizes.Levels.Select(level => (level.Key, level.FromDepthMm, level.FromWidthMm))
            .ShouldBe([("minor", 0, 0), ("moderate", 50, 300), ("severe", 100, 500)]);
        (await other.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_picture_becomes_an_example_and_leaves_again()
    {
        await using var app = new EvidenceApp(containers);
        using var staff = app.SignIn(out var sender, Permissions.MarkPictures);
        using var senior = app.SignIn(out _, Permissions.SettleMarks);
        var id = await app.AddPictureAsync(sender);
        await app.KeepContentAsync(id);
        (await OpenAsync(staff, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ChangeAsync(staff, "thin_crack", id)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await ChangeAsync(senior, "thin_crack", id)).EnsureSuccessStatusCode();
        (await ChangeAsync(senior, "thin_crack", id)).EnsureSuccessStatusCode();
        (await ReadAsync(staff)).Examples.ShouldBe([new GuideExample("thin_crack", id)]);
        (await OpenAsync(staff, id)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await app.ChangeAsync(id, upload => upload.Hide(app.Clock.GetUtcNow()));
        (await ReadAsync(staff)).Examples.ShouldBeEmpty();

        (await ChangeAsync(senior, "thin_crack", id, isShown: false)).EnsureSuccessStatusCode();
        (await ChangeAsync(senior, "thin_crack", id, isShown: false)).EnsureSuccessStatusCode();
        (await OpenAsync(staff, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ChangeAsync(senior, "thin_crack", id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unknown_names_unknown_pictures_and_too_many_pictures_are_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var senior = app.SignIn(out var sender, Permissions.SettleMarks, Permissions.MarkPictures);
        await app.SetAsync(EvidenceSettings.GuidePictures, "1");
        var first = await app.AddPictureAsync(sender);
        var second = await app.AddPictureAsync(sender);

        (await CodesOf(ChangeAsync(senior, "dragon", first))).ShouldBe([TrainingErrorCodes.UnknownName]);
        (await CodesOf(ChangeAsync(senior, null, first))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOf(ChangeAsync(senior, "oil", Guid.Empty))).ShouldBe([RequestErrorCodes.Required]);
        (await CodesOf(ChangeAsync(senior, "oil", Guid.NewGuid()))).ShouldBe([TrainingErrorCodes.Unknown]);
        (await ChangeAsync(senior, "oil", first)).EnsureSuccessStatusCode();
        (await CodesOf(ChangeAsync(senior, "oil", second))).ShouldBe([TrainingErrorCodes.GuideFull]);
        (await ChangeAsync(senior, "tar", second)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task A_person_who_takes_the_pictures_back_empties_the_guide()
    {
        await using var app = new EvidenceApp(containers);
        using var senior = app.SignIn(out var sender, Permissions.SettleMarks, Permissions.MarkPictures);
        var id = await app.AddPictureAsync(sender);
        (await ChangeAsync(senior, "oil", id)).EnsureSuccessStatusCode();

        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<ITrainingStore>().ForgetAsync(sender, Token);
            return 0;
        });

        (await OpenAsync(senior, id)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public void A_guide_with_a_gap_an_extra_name_or_an_unknown_source_never_starts()
    {
        var file = TrainingFile.Read().Guide;
        var names = new Dictionary<string, ChoiceText> { ["en"] = new("Oil") };
        var texts = new Dictionary<string, GuideText> { ["en"] = new("A stain.") };
        var choices = new MarkingChoices(1, 0.1, [], [new MarkingChoice("oil", names)], [], [], []);
        var good = file with { Ignored = [], Entries = new Dictionary<string, GuideEntry> { ["oil"] = new(texts) } };

        good.ToGuide(choices).Kinds.ShouldHaveSingleItem().Key.ShouldBe("oil");
        Refuse(good with { Entries = new Dictionary<string, GuideEntry>() }, "oil");
        Refuse(good with { Entries = new Dictionary<string, GuideEntry>(good.Entries) { ["dragon"] = new(texts) } }, "dragon");
        Refuse(good with { Entries = new Dictionary<string, GuideEntry> { ["oil"] = new(texts, new OfficialWord("nobody", "Oil")) } }, "nobody");
        Refuse(good with { Sizes = good.Sizes with { Source = "nowhere" } }, "nowhere");

        void Refuse(GuideFile wrong, string name) =>
            Should.Throw<InvalidOperationException>(() => wrong.ToGuide(choices)).Message.ShouldContain(name);
    }

    private static async Task<PictureGuide> ReadAsync(HttpClient staff) =>
        await (await staff.GetAsync(Path, Token)).ReadAsync<PictureGuide>();

    private static Task<HttpResponseMessage> OpenAsync(HttpClient staff, Guid id) => staff.GetAsync($"{Path}/{id}/file", Token);

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient staff, string? kind, Guid id, bool isShown = true) =>
        staff.PutAsJsonAsync($"{Path}/examples", new ChangeGuideExample(kind, id, isShown), Token);

    private static async Task<string[]> CodesOf(Task<HttpResponseMessage> answer) => [.. await (await answer).ReadCodesAsync()];
}
