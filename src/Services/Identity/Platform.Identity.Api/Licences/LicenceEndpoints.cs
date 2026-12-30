using Platform.Identity.Application.Licences;
using Platform.ServiceDefaults.Http;

namespace Platform.Identity.Api.Licences;

internal static class LicenceEndpoints
{
    private const string Path = "/admin/services";

    public static void MapLicences(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOpenServices, OpenServices>("/open-services");
        endpoints.MapQuery<ReadServices, IReadOnlyList<ServiceRow>>(Path);
        endpoints.MapCommand<ChangeService, ServiceRow>(HttpMethod.Post, Path);
    }
}
