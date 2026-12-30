using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Infrastructure.Persistence;
using Platform.Evidence.Tests.Reports;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Models;

public sealed class BringInModelTests(Containers containers)
{
    private static readonly byte[] _network = [1, 2, 3, 4];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_package_appears_with_its_scores_and_its_network_is_kept()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        await app.MakeSetAsync(owner, account);
        var facts = ModelSamples.Facts(_network, 0.8, ("light.night", 0.7));

        var model = await (await owner.BringInAsync(ModelSamples.Pack(facts, _network))).ReadAsync<ModelView>();
        model.Number.ShouldBe(1);
        Write(model.Facts).ShouldBe(Write(facts));
        (await owner.BringInModelAsync(9)).Number.ShouldBe(2);

        var newest = await (await owner.GetAsync(ModelSamples.Path + "?size=1", Token)).ReadAsync<Page<ModelView>>();
        (newest.Items.Single().Number, newest.HasMore).ShouldBe((2, true));
        var oldest = await (await owner.GetAsync(ModelSamples.Path + "?before=2", Token)).ReadAsync<Page<ModelView>>();
        Write(oldest.Items.Single().Facts).ShouldBe(Write(facts));

        var key = await app.UseAsync(services => Task.FromResult(
            services.GetRequiredService<EvidenceContext>().Set<PotholeModel>().Single(kept => kept.Number == 1).FileKey));
        await using var opened = await app.Services.GetRequiredService<IFileStore>().OpenAsync(FilePlace.Models, key, null, Token);
        using var memory = new MemoryStream();
        await opened!.Content.CopyToAsync(memory, Token);
        memory.ToArray().ShouldBe(_network);
    }

    [Fact]
    public async Task The_same_model_an_unknown_set_and_unknown_types_are_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = app.SignIn(out var account, Permissions.ManageModels, Permissions.MarkPictures);
        var facts = ModelSamples.Facts(_network);
        await ShouldFailAsync(owner, ModelSamples.Pack(facts, _network), TrainingErrorCodes.UnknownSet);
        await app.MakeSetAsync(owner, account);
        await ShouldFailAsync(owner, ModelSamples.Pack(facts with { Dangers = ["dragon"] }, _network), ModelErrorCodes.UnknownNames);
        await ShouldFailAsync(owner, ModelSamples.Pack(facts with { Lookalikes = ["dragon"] }, _network), ModelErrorCodes.UnknownNames);

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 3).Select(_ => owner.BringInAsync(ModelSamples.Pack(facts, _network))));
        answers.Count(answer => answer.IsSuccessStatusCode).ShouldBe(1);
        await ShouldFailAsync(owner, ModelSamples.Pack(facts, _network), ModelErrorCodes.Same, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_wrong_file_is_refused()
    {
        await using var app = new EvidenceApp(containers);
        using var owner = await app.SignInAsync(Permissions.ManageModels);
        var facts = ModelSamples.Facts(_network);
        var whole = ModelSamples.Pack(facts, _network);

        foreach (var package in new[]
        {
            [],
            "no package"u8.ToArray(),
            whole[..(whole.Length / 2)],
            ModelSamples.Pack(("other.json", _network)),
            ModelSamples.Pack(("model.json", "{}"u8.ToArray())),
            ModelSamples.Pack(("model.json", Encoding.UTF8.GetBytes(new string(' ', 1048577)))),
            ModelSamples.Pack(facts),
            ModelSamples.Pack(facts with { Input = new ModelInput(0, [], []) }, _network),
            ModelSamples.Pack(facts with { Scores = facts.Scores with { Level = 2 } }, _network),
        })
        {
            await ShouldFailAsync(owner, package, ModelErrorCodes.Unreadable);
        }

        await ShouldFailAsync(owner, ModelSamples.Pack(facts, [1, 2, 3, 5]), ModelErrorCodes.Damaged);
    }

    [Fact]
    public async Task Too_large_a_package_is_refused()
    {
        var limits = new ModelPackageLimits(3, 100_000, "model.json");
        await using var content = new MemoryStream(ModelSamples.Pack(ModelSamples.Facts(_network), _network));
        var opened = await ModelPackage.OpenAsync(content, limits, Token);
        opened.Errors.Single().Code.ShouldBe(ModelErrorCodes.TooLarge);
    }

    [Fact]
    public async Task Only_the_right_people_with_a_reason_bring_in_a_model()
    {
        await using var app = new EvidenceApp(containers);
        using var marker = await app.SignInAsync(Permissions.MarkPictures);
        using var owner = await app.SignInAsync(Permissions.ManageModels);
        (await marker.BringInAsync(_network)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await marker.GetAsync(ModelSamples.Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await marker.GetAsync($"{ModelSamples.Path}/names", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var names = await (await owner.GetAsync($"{ModelSamples.Path}/names", Token)).ReadAsync<MarkingChoices>();
        names.Dangers.ShouldContain(danger => danger.Key == "pothole");
        await ShouldFailAsync(owner, _network, RequestErrorCodes.Required, reason: null);
    }

    private static string Write(ModelFacts facts) => JsonSerializer.Serialize(facts);

    private static async Task ShouldFailAsync(
        HttpClient owner,
        byte[] package,
        string code,
        HttpStatusCode status = HttpStatusCode.BadRequest,
        string? reason = ModelSamples.Reason)
    {
        var answer = await owner.BringInAsync(package, reason);
        answer.StatusCode.ShouldBe(status);
        (await answer.ReadCodesAsync()).ShouldBe([code]);
    }
}
