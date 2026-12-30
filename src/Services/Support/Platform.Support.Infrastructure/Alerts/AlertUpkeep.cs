using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Persistence;
using Platform.Support.Application;
using Platform.Support.Application.Alerts;
using Platform.Support.Domain.Alerts;
using Platform.Support.Infrastructure.Persistence;

namespace Platform.Support.Infrastructure.Alerts;

public sealed class AlertOptions
{
    public const string Section = "Alerts";

    [Required]
    public TimeSpan? LookEvery { get; set; }
}

public sealed class AlertWatch(
    IServiceScopeFactory scopes, AlertOptions options, TimeProvider clock, ILogger<AlertWatch> logger)
    : RepeatedWork(scopes, options.LookEvery!.Value, clock, logger)
{
    protected override Task WorkAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<AlertWarnings>().WarnAsync(cancellationToken);
}

internal sealed class AlertCleaner(SupportContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var old = now.AddDays(-values.WholeNumber(SupportSettings.AlertDays));
        var oldPlace = now.AddDays(-values.WholeNumber(SupportSettings.AlertPlaceDays));
        await context.DutyMembers.Where(member => member.Until < now).ExecuteDeleteAsync(cancellationToken);
        await context.EmergencyAlerts
            .Where(alert => alert.State == AlertState.Closed && (alert.HasLeft || alert.ClosedAt < old))
            .ExecuteDeleteAsync(cancellationToken);
        await context.EmergencyAlerts
            .Where(alert => alert.State == AlertState.Closed && alert.ClosedAt < oldPlace && alert.Place != null)
            .ExecuteUpdateAsync(change => change.SetProperty(alert => alert.Place, (AlertPlace?)null), cancellationToken);
    }
}
