using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;


namespace Platform.Messages;

public static class PretendEndpoints
{
    private const string Path = "/pretend/messages";

    public static void MapPretendMessages(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetService<PretendInbox>() is { } inbox)
        {
            app.MapGet(Path, () => inbox.Messages);
        }
    }
}
