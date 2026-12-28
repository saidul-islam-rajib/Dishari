using Platform.Accounts.Application.Settings;
using Platform.Application;
using Platform.ServiceDefaults.Http;

namespace Platform.Accounts.Api.Settings;

internal static class SettingEndpoints
{
    private const string Path = "/admin/settings";

    public static void MapSettings(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ListSettings, IReadOnlyList<SettingView>>(Path);
        endpoints.MapCommand<ChangeSetting, SettingView>(HttpMethod.Put, Path);
        endpoints.MapQuery<ReadSettingHistory, Page<SettingChangeView>>($"{Path}/{{key}}/history");
        endpoints.MapCommand<UndoSettingChange, SettingView>(HttpMethod.Post, $"{Path}/undo");
    }
}
