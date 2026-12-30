using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Platform.Domain;
using Platform.Evidence.Domain.Models;

namespace Platform.Evidence.Application.Models;

public sealed record ModelPackageLimits(long MostBytes, long MostFactsBytes, string Facts);

public sealed class ModelPackage : IAsyncDisposable
{
    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly FileStream _network;

    private ModelPackage(ModelFacts facts, FileStream network)
    {
        Facts = facts;
        _network = network;
    }

    public ModelFacts Facts { get; }

    public Stream Network => _network;

    public static async Task<Result<ModelPackage>> OpenAsync(
        Stream content, ModelPackageLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limits);

        try
        {
            await using var zip = await ZipArchive.CreateAsync(content, ZipArchiveMode.Read, leaveOpen: true, null, cancellationToken);
            return await OpenAsync(zip, limits, cancellationToken);
        }
        catch (Exception fault) when (fault is InvalidDataException or JsonException or EndOfStreamException)
        {
            return Refuse(ModelErrorCodes.Unreadable);
        }
    }

    public ValueTask DisposeAsync() => _network.DisposeAsync();

    private static async Task<Result<ModelPackage>> OpenAsync(
        ZipArchive zip, ModelPackageLimits limits, CancellationToken cancellationToken)
    {
        if (zip.GetEntry(limits.Facts) is not { } page || page.Length > limits.MostFactsBytes)
        {
            return Refuse(ModelErrorCodes.Unreadable);
        }

        await using var text = await page.OpenAsync(cancellationToken);

        if (await JsonSerializer.DeserializeAsync<ModelFacts>(text, _format, cancellationToken) is not { IsWhole: true } facts
            || zip.GetEntry(facts.Network.File) is not { } file)
        {
            return Refuse(ModelErrorCodes.Unreadable);
        }

        if (file.Length > limits.MostBytes)
        {
            return Refuse(ModelErrorCodes.TooLarge);
        }

        var network = new FileStream(
            Path.GetTempFileName(),
            new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.ReadWrite,
                Options = FileOptions.DeleteOnClose | FileOptions.Asynchronous,
            });
        var package = new ModelPackage(facts, network);

        try
        {
            await using (var stream = await file.OpenAsync(cancellationToken))
            {
                await stream.CopyToAsync(network, cancellationToken);
            }

            network.Position = 0;
            var fingerprint = Convert.ToHexStringLower(await SHA256.HashDataAsync(network, cancellationToken));
            network.Position = 0;

            if (fingerprint == facts.Network.Sha256 && network.Length == facts.Network.Bytes)
            {
                return package;
            }
        }
        catch
        {
            await package.DisposeAsync();
            throw;
        }

        await package.DisposeAsync();
        return Refuse(ModelErrorCodes.Damaged);
    }

    private static Error Refuse(string code) => new(code, ErrorKind.Invalid, "package");
}
