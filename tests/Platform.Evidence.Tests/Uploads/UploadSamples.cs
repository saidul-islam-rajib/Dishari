using System.Net.Http.Json;
using System.Security.Cryptography;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.Testing;

namespace Platform.Evidence.Tests.Uploads;

internal sealed class SampleFile
{
    private const int PartBytes = UploadPlan.SmallestPartBytes;

    private readonly byte[][] _parts;

    public SampleFile(int bytes = 100, string contentType = "image/jpeg")
        : this(RandomNumberGenerator.GetBytes(bytes), contentType)
    {
    }

    private SampleFile(byte[] content, string contentType, Guid? id = null)
    {
        Content = content;
        _parts = [.. Content.Chunk(PartBytes)];
        Start = new StartUpload(id ?? Guid.CreateVersion7(), contentType, content.Length, PartBytes, Fingerprint.OfParts(_parts.Select(HashOf)));
    }

    public byte[] Content { get; }

    public StartUpload Start { get; }

    public Guid Id => Start.Id;

    public string Path => $"/uploads/{Id}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public SampleFile Named(Guid id) => new(Content, Start.ContentType!, id);

    public SampleFile Copy() => new(Content, Start.ContentType!);

    public Task<HttpResponseMessage> StartAsync(HttpClient phone, StartUpload? other = null) =>
        phone.PostAsJsonAsync("/uploads", other ?? Start, Token);

    public Task<HttpResponseMessage> SendPartAsync(HttpClient phone, int number) =>
        SendPartAsync(phone, number, _parts[number - 1]);

    public async Task<HttpResponseMessage> SendPartAsync(HttpClient phone, int number, byte[] bytes, string? fingerprint = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"{Path}/parts/{number}") { Content = new ByteArrayContent(bytes) };
        request.Headers.Add("Part-Fingerprint", fingerprint ?? HashOf(bytes));
        return await phone.SendAsync(request, Token);
    }

    public Task<HttpResponseMessage> FinishAsync(HttpClient phone) =>
        phone.PostAsJsonAsync("/uploads/finish", new FinishUpload(Id), Token);

    public async Task<UploadView> SendAsync(HttpClient phone)
    {
        await (await StartAsync(phone)).ReadAsync<UploadView>();

        for (var number = 1; number <= _parts.Length; number++)
        {
            await (await SendPartAsync(phone, number)).ReadAsync<PartKept>();
        }

        return await (await FinishAsync(phone)).ReadAsync<UploadView>();
    }

    private static string HashOf(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
