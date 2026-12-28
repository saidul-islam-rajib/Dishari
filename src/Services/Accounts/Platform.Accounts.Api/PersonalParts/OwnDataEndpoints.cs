using Microsoft.Net.Http.Headers;
using Platform.Accounts.Application.PersonalParts;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.PersonalParts;

internal static class OwnDataEndpoints
{
    private const string Path = "/account/data";
    private const string FileName = "my-data.json";

    public static void MapOwnData(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOwnData, OwnData>(Path).AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Response.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment") { FileName = FileName }.ToString();
            return next(context);
        });
        endpoints.MapCommand<DeleteOwnData, Unit>(HttpMethod.Post, $"{Path}/delete");
    }
}
