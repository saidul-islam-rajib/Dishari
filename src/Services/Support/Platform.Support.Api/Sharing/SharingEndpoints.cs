using Platform.ServiceDefaults.Http;
using Platform.Support.Application.Sharing;

namespace Platform.Support.Api.Sharing;

internal static class SharingEndpoints
{
    private const string Path = "/ride-sharing";

    public static void MapSharing(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadShareChoice, ShareChoiceView>(Path);
        endpoints.MapCommand<ChooseSharing, ShareChoiceView>(HttpMethod.Put, Path);
    }
}
