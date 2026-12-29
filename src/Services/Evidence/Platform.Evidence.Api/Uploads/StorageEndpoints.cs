using Platform.Evidence.Application.Files;
using Platform.ServiceDefaults.Http;

namespace Platform.Evidence.Api.Uploads;

internal static class StorageEndpoints
{
    public static void MapStorage(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapQuery<GetStorage, StorageView>("/admin/storage");
}
