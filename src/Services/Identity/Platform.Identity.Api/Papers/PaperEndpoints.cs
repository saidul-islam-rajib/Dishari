using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Papers;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Papers;

internal static class PaperEndpoints
{
    private const string PicturePath = "/pictures/{id:guid}";

    public static void MapPapers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<GivePaper, OwnRider>(HttpMethod.Post, "/rider/papers");
        endpoints.MapPut(PicturePath, KeepAsync);
        endpoints.MapGet(PicturePath, async (Guid id, HttpContext context, IDispatcher dispatcher) =>
            (await dispatcher.SendAsync<ViewOwnPicture, PictureView>(new ViewOwnPicture(id), context.RequestAborted)).ToPicture(context));
    }

    public static IResult ToPicture(this Result<PictureView> result, HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        return result.Succeeded ? Results.Bytes(result.Value.Content, result.Value.Format) : result.ToResponse();
    }

    private static async Task<IResult> KeepAsync(
        Guid id, HttpRequest request, ICurrentUser user, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        if (user.AccountId is null)
        {
            return Refuse(new Error(RequestErrorCodes.SignInRequired, ErrorKind.Unauthenticated));
        }

        if (request.ContentLength > KeepPicture.LargestBytes)
        {
            return Refuse(new Error(PaperErrorCodes.TooLarge, ErrorKind.Invalid));
        }

        using var content = new MemoryStream();
        var buffer = new byte[64 * 1024];

        while (await request.Body.ReadAsync(buffer, cancellationToken) is var read and > 0)
        {
            if (content.Length + read > KeepPicture.LargestBytes)
            {
                return Refuse(new Error(PaperErrorCodes.TooLarge, ErrorKind.Invalid));
            }

            content.Write(buffer, 0, read);
        }

        return (await dispatcher.SendAsync<KeepPicture, PictureKept>(new KeepPicture(id, content.ToArray()), cancellationToken))
            .ToResponse();
    }

    private static IResult Refuse(Error error) => Result.Failure<PictureKept>(error).ToResponse();
}
