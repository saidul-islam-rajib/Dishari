using System.Net;
using System.Text;
using Amazon.S3;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Tests.Running;

namespace Platform.Evidence.Tests.Files;

public sealed class FileStoreTests(Containers containers)
{
    private const string Kind = "video/mp4";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_file_sent_in_parts_out_of_order_is_whole_again()
    {
        await using var app = new EvidenceApp(containers);
        var store = Open(app);
        var key = NewKey();
        var first = new string('a', 5 * 1024 * 1024);
        var upload = await store.StartAsync(key, Kind, Token);

        var second = await KeepAsync(store, key, upload, 2, "end");
        await KeepAsync(store, key, upload, 1, "wrong try");
        var again = await KeepAsync(store, key, upload, 1, first);
        await store.FinishAsync(key, upload, [second, again], Token);

        (await ReadAsync(store, FilePlace.Incoming, key)).ShouldBe(first + "end");
    }

    [Fact]
    public async Task One_piece_of_a_file_can_be_opened()
    {
        await using var app = new EvidenceApp(containers);
        var store = Open(app);
        var key = await SaveAsync(store, "0123456789");

        await using var piece = await store.OpenAsync(FilePlace.Incoming, key, new FileRange(2, 4), Token);
        piece!.Length.ShouldBe(3);
        piece.Total.ShouldBe(10);
        piece.Kind.ShouldBe(Kind);
        using var reader = new StreamReader(piece.Content);
        (await reader.ReadToEndAsync(Token)).ShouldBe("234");

        await using var rest = await store.OpenAsync(FilePlace.Incoming, key, new FileRange(7, null), Token);
        rest!.Length.ShouldBe(3);
    }

    [Fact]
    public async Task A_missing_deleted_or_cancelled_file_is_not_there()
    {
        await using var app = new EvidenceApp(containers);
        var store = Open(app);
        (await store.OpenAsync(FilePlace.Checked, NewKey(), null, Token)).ShouldBeNull();

        var key = await SaveAsync(store, "short");
        await store.DeleteAsync(FilePlace.Incoming, key, Token);
        await store.DeleteAsync(FilePlace.Incoming, key, Token);
        (await store.OpenAsync(FilePlace.Incoming, key, null, Token)).ShouldBeNull();

        var stopped = NewKey();
        var upload = await store.StartAsync(stopped, Kind, Token);
        await KeepAsync(store, stopped, upload, 1, "half");
        await store.CancelAsync(stopped, upload, Token);
        await store.CancelAsync(stopped, upload, Token);
        (await store.OpenAsync(FilePlace.Incoming, stopped, null, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task A_locked_file_leaves_its_place_and_even_the_service_can_not_open_it()
    {
        await using var app = new EvidenceApp(containers);
        var store = Open(app);
        var key = await SaveAsync(store, "never to be seen");

        await store.LockAsync(FilePlace.Incoming, key, Token);

        (await store.OpenAsync(FilePlace.Incoming, key, null, Token)).ShouldBeNull();
        (await Should.ThrowAsync<AmazonS3Exception>(() => store.OpenAsync(FilePlace.Locked, key, null, Token)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Nobody_opens_a_file_without_a_key_or_with_a_wrong_one()
    {
        await using var app = new EvidenceApp(containers);
        var key = await SaveAsync(Open(app), "private");
        using var stranger = new HttpClient();
        foreach (var address in new[] { $"incoming/{key}", "incoming", string.Empty })
        {
            (await stranger.GetAsync(new Uri(new Uri(containers.Storage.Address), address), Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        await using var wrong = new EvidenceApp(containers) { StorageKey = containers.Storage.VisionKey };
        (await Should.ThrowAsync<AmazonS3Exception>(() => Open(wrong).OpenAsync(FilePlace.Incoming, key, null, Token)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_service_stays_ready_and_says_so_while_the_storage_is_off()
    {
        await using var app = new EvidenceApp(containers) { StorageAddress = "http://127.0.0.1:1" };
        using var client = app.CreateClient();

        var answer = await client.GetAsync("/health/ready", Token);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await answer.Content.ReadAsStringAsync(Token)).ShouldContain("\"storage\":\"Degraded\"");
    }

    [Theory]
    [InlineData("Storage:Key", "")]
    [InlineData("Storage:Places:Locked", "checked")]
    public async Task Storage_without_a_key_or_with_shared_places_stops_the_start(string name, string value)
    {
        await using var app = new EvidenceApp(containers);
        await using var wrong = app.WithWebHostBuilder(host => host.UseSetting(name, value));
        Should.Throw<Exception>(wrong.CreateClient);
    }

    private static IFileStore Open(EvidenceApp app) => app.Services.GetRequiredService<IFileStore>();

    private static string NewKey() => Guid.NewGuid().ToString();

    private static async Task<string> SaveAsync(IFileStore store, string text)
    {
        var key = NewKey();
        var upload = await store.StartAsync(key, Kind, Token);
        await store.FinishAsync(key, upload, [await KeepAsync(store, key, upload, 1, text)], Token);
        return key;
    }

    private static async Task<StoredPart> KeepAsync(IFileStore store, string key, string upload, int number, string text)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(text));
        return await store.KeepPartAsync(key, upload, number, content, content.Length, Token);
    }

    private static async Task<string> ReadAsync(IFileStore store, FilePlace place, string key)
    {
        await using var file = await store.OpenAsync(place, key, null, Token);
        using var reader = new StreamReader(file!.Content);
        return await reader.ReadToEndAsync(Token);
    }
}
