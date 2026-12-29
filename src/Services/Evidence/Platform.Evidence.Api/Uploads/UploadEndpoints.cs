using Microsoft.AspNetCore.WebUtilities;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Uploads;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Uploads;

internal static class UploadEndpoints
{
    public const string FingerprintHeader = "Part-Fingerprint";

    private const int KeptInMemory = 64 * 1024;

    public static void MapUploads(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<StartUpload, UploadView>(HttpMethod.Post, "/uploads");
        endpoints.MapQuery<ListOwnUploads, Page<OwnUpload>>("/uploads");
        endpoints.MapCommand<DeleteUpload, Unit>(HttpMethod.Post, "/uploads/delete");
        endpoints.MapQuery<GetUpload, UploadView>("/uploads/{id:guid}");
        endpoints.MapCommand<FinishUpload, UploadView>(HttpMethod.Post, "/uploads/finish");
        endpoints.MapPut("/uploads/{id:guid}/parts/{number:int}", KeepAsync);
    }

    private static async Task<IResult> KeepAsync(
        Guid id,
        int number,
        HttpRequest request,
        ICurrentUser user,
        IDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        if (user.AccountId is null)
        {
            return Refuse(new Error(RequestErrorCodes.SignInRequired, ErrorKind.Unauthenticated));
        }

        await using var content = new FileBufferingReadStream(
            request.Body, KeptInMemory, StartUploadValidator.LargestPartBytes, Path.GetTempPath());

        try
        {
            await content.DrainAsync(cancellationToken);
        }
        catch (IOException) when (!cancellationToken.IsCancellationRequested)
        {
            return Refuse(new Error(UploadErrorCodes.WrongSize, ErrorKind.Invalid));
        }

        content.Position = 0;
        var part = new KeepPart(id, number, request.Headers[FingerprintHeader], content);
        return (await dispatcher.SendAsync<KeepPart, PartKept>(part, cancellationToken)).ToResponse();
    }

    private static IResult Refuse(Error error) => Result.Failure<PartKept>(error).ToResponse();
}
