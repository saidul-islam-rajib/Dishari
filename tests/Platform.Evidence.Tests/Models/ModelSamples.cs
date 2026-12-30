using System.IO.Compression;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Platform.Evidence.Application;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Tests.Running;
using Platform.Evidence.Tests.Training;
using Platform.Testing;

namespace Platform.Evidence.Tests.Models;

internal static class ModelSamples
{
    public const string Path = "/admin/models";
    public const string Reason = "Better at night";

    private const string FactsFile = "model.json";
    private const string NetworkFile = "model.onnx";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static ModelShare Share(double value, double margin = 0.05) =>
        new((int)(value * 100), 100, value, Math.Max(0, value - margin), Math.Min(1, value + margin));

    public static ModelFacts Facts(byte[] network, double total = 0.8, params (string Name, double Found)[] conditions) => new(
        "rf-detr",
        new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero),
        new ModelNetwork(NetworkFile, Convert.ToHexStringLower(SHA256.HashData(network)), network.Length),
        "Apache-2.0",
        "https://example.org",
        "example/weights@main",
        new ModelInput(576, [0.5, 0.5, 0.5], [0.25, 0.25, 0.25]),
        ["pothole", "water"],
        ["shadow"],
        new ModelSet(1, new string('a', 64), []),
        0.1,
        new ModelScores(
            0.6,
            new ModelAverage(total, total - 0.05, Math.Min(1, total + 0.05)),
            new ModelScore(100, Share(total), Share(0.95), true),
            [new NamedScore("pothole", 100, Share(total), Share(0.95), true)],
            [.. conditions.Select(condition => new NamedScore(condition.Name, 100, Share(condition.Found), Share(0.95), true))],
            [new ModelMistake("shadow", 3)]),
        new ModelComparison("higher_score", true, []));

    public static byte[] Pack(ModelFacts facts, byte[]? network = null) => Pack(
        (FactsFile, JsonSerializer.SerializeToUtf8Bytes(facts, JsonSerializerOptions.Web)), (NetworkFile, network));

    public static byte[] Pack(params (string Name, byte[]? Content)[] files)
    {
        using var memory = new MemoryStream();

        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files.Where(file => file.Content is not null))
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(content!);
            }
        }

        return memory.ToArray();
    }

    public static async Task<HttpResponseMessage> BringInAsync(this HttpClient owner, byte[] package, string? reason = Reason)
    {
        using var content = new ByteArrayContent(package);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        return await owner.PostAsync(reason is null ? Path : $"{Path}?reason={Uri.EscapeDataString(reason)}", content, Token);
    }

    public static async Task<ModelView> BringInModelAsync(this HttpClient owner, byte network, double total = 0.8, params (string Name, double Found)[] conditions) =>
        await (await owner.BringInAsync(Pack(Facts([network], total, conditions), [network]))).ReadAsync<ModelView>();

    public static async Task MakeSetAsync(this EvidenceApp app, HttpClient owner, Guid account)
    {
        await app.SetAsync(EvidenceSettings.SecondMarksPercent, "0");
        await app.SetAsync(EvidenceSettings.HiddenPercent, "0");
        await app.SetAsync(EvidenceSettings.TuningPercent, "0");
        await app.AddPictureAsync(account);
        var taken = await owner.TakePictureAsync();
        (await owner.MarkAsync(TrainingSamples.Marks(taken.Picture!.Id))).EnsureSuccessStatusCode();
        (await owner.PostAsync("/admin/training/sets", JsonContent.Create(new MakeTrainingSet(Reason)), Token))
            .EnsureSuccessStatusCode();
    }
}
