using Platform.Accounts.Application.Phones;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Phones;

internal static class PhoneEndpoints
{
    private const string Path = "/phones";

    public static void MapPhones(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapCommand<RegisterPhone, RegisteredPhone>(HttpMethod.Post, Path);
}
