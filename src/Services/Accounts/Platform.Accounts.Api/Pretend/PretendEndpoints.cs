using Platform.Accounts.Infrastructure.Messages;

namespace Platform.Accounts.Api.Pretend;

internal static class PretendEndpoints
{
    private const string Path = "/pretend/messages";

    public static void MapPretendMessages(this WebApplication app)
    {
        if (app.Services.GetService<PretendInbox>() is { } inbox)
        {
            app.MapGet(Path, () => inbox.Messages);
        }
    }
}
