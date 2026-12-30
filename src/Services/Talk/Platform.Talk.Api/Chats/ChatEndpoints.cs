using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Talk.Application.Chats;

namespace Platform.Talk.Api.Chats;

internal static class ChatEndpoints
{
    private const string Path = "/chats";

    public static void MapChats(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListChats, ChatList>(Path);
        endpoints.MapQuery<ReadChat, ChatView>($"{Path}/{{id}}");
        endpoints.MapQuery<ReadRideChats, IReadOnlyList<ChatRow>>("/rides/{id}/chats");
        endpoints.MapCommand<SendMessage, ChatMessageView>(HttpMethod.Post, $"{Path}/messages");
        endpoints.MapCommand<MarkRead, Unit>(HttpMethod.Post, $"{Path}/read");
        endpoints.MapCommand<StopMessages, Unit>(HttpMethod.Post, $"{Path}/stop");
        endpoints.MapCommand<OpenRideChats, IReadOnlyList<TeamChat>>(HttpMethod.Post, $"/admin{Path}/open");
    }
}
