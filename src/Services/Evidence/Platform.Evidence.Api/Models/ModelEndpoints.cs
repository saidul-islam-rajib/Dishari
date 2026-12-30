using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Models;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Models;

internal static class ModelEndpoints
{
    private const int KeptInMemory = 64 * 1024;

    public static void MapModels(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListModels, Page<ModelView>>("/admin/models");
        endpoints.MapPost("/admin/models", BringInAsync);
        endpoints.MapQuery<ReadModelNames, MarkingChoices>("/admin/models/names");
        endpoints.MapQuery<ReadLiveModel, LiveModelView>("/admin/models/live");
        endpoints.MapCommand<PutModelLive, LiveModelView>(HttpMethod.Post, "/admin/models/live");
        endpoints.MapCommand<ReturnToOldModel, LiveModelView>(HttpMethod.Post, "/admin/models/return");
        endpoints.MapCommand<StopModel, LiveModelView>(HttpMethod.Post, "/admin/models/stop");
    }

    private static async Task<IResult> BringInAsync(
        [FromQuery] string? reason,
        HttpContext context,
        IDispatcher dispatcher,
        ModelPackageLimits limits,
        CancellationToken cancellationToken)
    {
        var allowed = await dispatcher.SendAsync<ListModels, Page<ModelView>>(new ListModels(null, 1), cancellationToken);

        if (!allowed.Succeeded)
        {
            return allowed.ToResponse();
        }

        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = limits.MostBytes;
        }

        await using var content = new FileBufferingReadStream(
            context.Request.Body, KeptInMemory, limits.MostBytes, Path.GetTempPath());

        try
        {
            await content.DrainAsync(cancellationToken);
        }
        catch (IOException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<ModelView>([new Error(ModelErrorCodes.TooLarge, ErrorKind.Invalid, "package")]).ToResponse();
        }

        content.Position = 0;
        return (await dispatcher.SendAsync<BringInModel, ModelView>(new BringInModel(content, reason), cancellationToken)).ToResponse();
    }
}
