using Platform.Accounts.Application.Codes;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Codes;

internal static class CodeEndpoints
{
    private const string Path = "/codes";

    public static void MapCodes(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<RequestCode, CodeRequestView>(HttpMethod.Post, Path);
        endpoints.MapCommand<ResendCode, CodeRequestView>(HttpMethod.Post, $"{Path}/resend");
        endpoints.MapCommand<ConfirmCode, ConfirmedAccount>(HttpMethod.Post, $"{Path}/confirm");
    }
}
