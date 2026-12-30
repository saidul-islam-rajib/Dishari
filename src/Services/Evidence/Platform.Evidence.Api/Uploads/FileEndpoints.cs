using Microsoft.Net.Http.Headers;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Files;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Uploads;

internal static class FileEndpoints
{
    private const string RangeUnit = "bytes";

    public static void MapFiles(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<HideFile, Unit>(HttpMethod.Post, "/admin/uploads/hide");
        endpoints.MapQuery<ListStoppedViewers, IReadOnlyList<StoppedViewer>>("/admin/viewers/stopped");
        endpoints.MapCommand<EndViewStop, Unit>(HttpMethod.Post, "/admin/viewers/resume");
        endpoints.MapFile("/uploads/{id:guid}/file", (id, range) => new ViewOwnFile(id, range));
        endpoints.MapFile("/admin/uploads/{id:guid}/file", (id, range) => new ViewFile(id, range));
    }

    public static void MapFile<TQuery>(this IEndpointRouteBuilder endpoints, string path, Func<Guid, WantedRange?, TQuery> ask)
        where TQuery : class, IQuery<FileView> =>
        endpoints.MapGet(path, (Guid id, HttpContext context, IDispatcher dispatcher) =>
            ShowAsync(ask(id, ReadRange(context.Request)), context, dispatcher));

    private static async Task ShowAsync<TQuery>(TQuery query, HttpContext context, IDispatcher dispatcher)
        where TQuery : class, IQuery<FileView>
    {
        var result = await dispatcher.SendAsync<TQuery, FileView>(query, context.RequestAborted);
        var response = context.Response;
        response.Headers.CacheControl = "no-store";

        if (!result.Succeeded)
        {
            await result.ToResponse().ExecuteAsync(context);
            return;
        }

        await using var file = result.Value.File;
        response.Headers.AcceptRanges = RangeUnit;
        response.Headers.XContentTypeOptions = "nosniff";
        response.ContentType = file.Kind;
        response.ContentLength = file.Length;

        if (result.Value.Range is { } range)
        {
            response.StatusCode = StatusCodes.Status206PartialContent;
            response.Headers.ContentRange = new ContentRangeHeaderValue(range.From, range.From + file.Length - 1, file.Total).ToString();
        }

        await file.Content.CopyToAsync(response.Body, context.RequestAborted);
    }

    private static WantedRange? ReadRange(HttpRequest request) =>
        request.GetTypedHeaders().Range is { Ranges: { Count: 1 } ranges } header && header.Unit == RangeUnit
            ? new WantedRange(ranges.First().From, ranges.First().To)
            : null;
}
