using Platform.Identity.Application.Rules;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Rules;

internal static class RuleEndpoints
{
    private const string TeamPath = "/admin/paper-rules";

    public static void MapRules(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadJoinInfo, JoinInfo>("/join");
        endpoints.MapQuery<ReadPaperRules, PaperRules>(TeamPath);
        endpoints.MapCommand<ChangePaperRule, CurrentNeeds>(HttpMethod.Post, TeamPath);
    }
}
