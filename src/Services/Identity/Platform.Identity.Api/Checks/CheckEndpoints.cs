using Platform.Application;
using Platform.Identity.Api.Papers;
using Platform.Identity.Application.Checks;
using Platform.Identity.Application.Papers;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Checks;

internal static class CheckEndpoints
{
    private const string Path = "/admin/papers";
    private const string RiderPath = "/admin/riders";

    public static void MapChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListChecks, IReadOnlyList<CheckRow>>(Path);
        endpoints.MapQuery<ReadPaperWords, PaperWords>($"{Path}/words");
        endpoints.MapCommand<OpenPapers, PersonForTeam>(HttpMethod.Post, $"{Path}/open");
        endpoints.MapPost($"{Path}/picture", OpenAsync);
        endpoints.MapCommand<AcceptPaper, PersonForTeam>(HttpMethod.Post, $"{Path}/accept");
        endpoints.MapCommand<RefusePaper, PersonForTeam>(HttpMethod.Post, $"{Path}/refuse");
        endpoints.MapCommand<MarkWoman, PersonForTeam>(HttpMethod.Post, $"{Path}/mark");
        endpoints.MapQuery<ListRiderAccounts, Page<RiderRow>>(RiderPath);
        endpoints.MapCommand<ApproveRider, PersonForTeam>(HttpMethod.Post, $"{RiderPath}/approve");
        endpoints.MapCommand<RefuseRider, PersonForTeam>(HttpMethod.Post, $"{RiderPath}/refuse");
        endpoints.MapCommand<StopRider, PersonForTeam>(HttpMethod.Post, $"{RiderPath}/stop");
        endpoints.MapCommand<ResumeRider, PersonForTeam>(HttpMethod.Post, $"{RiderPath}/resume");
    }

    private static async Task<IResult> OpenAsync(OpenPaperPicture request, HttpContext context, IDispatcher dispatcher) =>
        (await dispatcher.SendAsync<OpenPaperPicture, PictureView>(request, context.RequestAborted)).ToPicture(context);
}
