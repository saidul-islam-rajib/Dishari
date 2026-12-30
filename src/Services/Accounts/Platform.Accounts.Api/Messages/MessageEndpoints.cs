using Platform.Accounts.Application.Messages;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Messages;

internal static class MessageEndpoints
{
    public static void MapSentMessages(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapQuery<ListOwnMessages, IReadOnlyList<SentMessageView>>("/account/messages");
}
