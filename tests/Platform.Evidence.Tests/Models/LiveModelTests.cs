using System.Net;
using System.Net.Http.Json;
using Platform.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Models;

public sealed class LiveModelTests(Containers containers)
{
    private const string Live = ModelSamples.Path + "/live";
    private const string Back = ModelSamples.Path + "/return";
    private const string Stop = ModelSamples.Path + "/stop";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_better_model_goes_live_and_one_tap_brings_the_old_one_back()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = await StartAsync(app);
        (await ReadAsync(owner)).ShouldBe(new LiveModelView(null, false, null));

        (await ChangeAsync(owner, Live, new PutModelLive(1, null, "First"))).ShouldBe(new LiveModelView(1, true, null));
        (await ChangeAsync(owner, Live, new PutModelLive(3, 1, "Better"))).ShouldBe(new LiveModelView(3, true, 1));
        (await ChangeAsync(owner, Back, new ReturnToOldModel(3, "Too many warnings"))).ShouldBe(new LiveModelView(1, true, null));
        await ShouldFailAsync(await SendAsync(owner, Back, new ReturnToOldModel(3, "Again")), HttpStatusCode.Conflict, ModelErrorCodes.ChangedMeanwhile);
        (await ChangeAsync(owner, Back, new ReturnToOldModel(1, "None at all"))).ShouldBe(new LiveModelView(null, false, null));
        await ShouldFailAsync(await SendAsync(owner, Back, new ReturnToOldModel(null, "Again")), HttpStatusCode.Conflict, ModelErrorCodes.NothingBefore);
        (await ReadAsync(owner)).Number.ShouldBeNull();
    }

    [Fact]
    public async Task A_stopped_model_can_come_back()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = await StartAsync(app);
        await ShouldFailAsync(await SendAsync(owner, Stop, new StopModel(null, "Quiet")), HttpStatusCode.Conflict, ModelErrorCodes.NoneLive);
        await ChangeAsync(owner, Live, new PutModelLive(1, null, "First"));
        (await ChangeAsync(owner, Stop, new StopModel(1, "Quiet"))).ShouldBe(new LiveModelView(null, true, 1));
        (await ChangeAsync(owner, Back, new ReturnToOldModel(null, "On again"))).ShouldBe(new LiveModelView(1, true, null));
    }

    [Fact]
    public async Task A_worse_unknown_or_live_model_is_refused_with_the_reasons()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = await StartAsync(app);
        await ChangeAsync(owner, Live, new PutModelLive(1, null, "First"));

        await ShouldFailAsync(
            await SendAsync(owner, Live, new PutModelLive(2, 1, "Try")),
            HttpStatusCode.Conflict,
            ModelErrorCodes.MissesMore,
            ModelErrorCodes.LowerScore);
        await ShouldFailAsync(await SendAsync(owner, Live, new PutModelLive(1, 1, "Try")), HttpStatusCode.Conflict, ModelErrorCodes.AlreadyLive);
        await ShouldFailAsync(await SendAsync(owner, Live, new PutModelLive(9, 1, "Try")), HttpStatusCode.NotFound, ModelErrorCodes.Unknown);
        (await ReadAsync(owner)).Number.ShouldBe(1);

        var models = (await (await owner.GetAsync(ModelSamples.Path, Token)).ReadAsync<Page<ModelView>>()).Items;
        models.Select(model => model.Faults.Count).ShouldBe([0, 2, 0]);
    }

    [Fact]
    public async Task Of_two_people_at_once_only_one_changes_the_live_model()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = await StartAsync(app);
        var answers = await Task.WhenAll(
            SendAsync(owner, Live, new PutModelLive(1, null, "One")), SendAsync(owner, Live, new PutModelLive(3, null, "Other")));
        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        await ShouldFailAsync(
            answers.Single(answer => !answer.IsSuccessStatusCode), HttpStatusCode.Conflict, ModelErrorCodes.ChangedMeanwhile);
    }

    [Fact]
    public async Task Only_the_right_people_with_a_reason_change_the_live_model()
    {
        await using var app = new EvidenceApp(containers);
        using var marker = await app.SignInAsync(Permissions.MarkPictures);
        using var owner = await app.SignInAsync(Permissions.ManageModels);
        (await marker.GetAsync(Live, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        foreach (var (path, allowed, silent) in new (string, object, object)[]
        {
            (Live, new PutModelLive(1, null, "First"), new PutModelLive(1, null, " ")),
            (Back, new ReturnToOldModel(null, "Back"), new ReturnToOldModel(null, null)),
            (Stop, new StopModel(null, "Stop"), new StopModel(null, null)),
        })
        {
            (await SendAsync(marker, path, allowed)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            await ShouldFailAsync(await SendAsync(owner, path, silent), HttpStatusCode.BadRequest, RequestErrorCodes.Required);
        }
    }

    private static async Task<HttpClient> StartAsync(EvidenceApp app)
    {
        var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        await app.MakeSetAsync(owner, account);
        await owner.BringInModelAsync(1, 0.8);
        await owner.BringInModelAsync(2, 0.7);
        await owner.BringInModelAsync(3, 0.9);
        return owner;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient owner, string path, object change) =>
        owner.PostAsJsonAsync(path, change, Token);

    private static async Task<LiveModelView> ChangeAsync(HttpClient owner, string path, object change) =>
        await (await SendAsync(owner, path, change)).ReadAsync<LiveModelView>();

    private static async Task<LiveModelView> ReadAsync(HttpClient owner) =>
        await (await owner.GetAsync(Live, Token)).ReadAsync<LiveModelView>();

    private static async Task ShouldFailAsync(HttpResponseMessage answer, HttpStatusCode status, params string[] codes)
    {
        answer.StatusCode.ShouldBe(status);
        (await answer.ReadCodesAsync()).ShouldBe(codes);
    }
}
