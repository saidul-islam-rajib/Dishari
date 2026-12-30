using Platform.Accounts.Application.QuickKeys;
using Platform.Domain;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.QuickKeys;

internal static class QuickKeyEndpoints
{
    private const string Path = "/quick-keys";

    public static void MapQuickKeys(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<KeepQuickKey, Unit>(HttpMethod.Post, Path);
        endpoints.MapCommand<AskQuickQuestion, QuickQuestion>(HttpMethod.Post, $"{Path}/question");
        endpoints.MapCommand<DropQuickKey, Unit>(HttpMethod.Post, $"{Path}/drop");
    }
}
