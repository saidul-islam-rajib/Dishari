using Platform.Domain;
using Platform.Live.Application.Corrections;
using Platform.ServiceDefaults.Http;

namespace Platform.Live.Api.Corrections;

internal static class CorrectionEndpoints
{
    private const string Path = "/admin/corrections";

    public static void MapCorrections(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<SendCorrection, Unit>(HttpMethod.Post, "/corrections");
        endpoints.MapQuery<ListCorrections, IReadOnlyList<CorrectionView>>(Path);
        endpoints.MapCommand<DecideCorrection, Unit>(HttpMethod.Post, $"{Path}/decide");
    }
}
