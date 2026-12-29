using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using Platform.Accounts.Application;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Cleaning;

public interface ICleaner
{
    Task CleanAsync(CancellationToken cancellationToken);
}

internal sealed class TokenCleaner(IOpenIddictTokenManager tokens, TokenOptions options, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken) =>
        await tokens.PruneAsync(clock.GetUtcNow() - options.KeepUsedFor!.Value, cancellationToken);
}

internal sealed class CodeCleaner(AccountsContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var hours = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.CodeKeepHours);
        var before = clock.GetUtcNow().AddHours(-hours);
        await context.CodeRequests.Where(request => request.RequestedAt < before).ExecuteDeleteAsync(cancellationToken);
    }
}

internal sealed class RecoveryCleaner(AccountsContext context, ISettings settings, TimeProvider clock) : ICleaner
{
    public async Task CleanAsync(CancellationToken cancellationToken)
    {
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(AccountSettings.RecoveryKeepDays);
        var before = clock.GetUtcNow().AddDays(-days);
        await context.Recoveries.Where(recovery => recovery.ExpiresAt < before).ExecuteDeleteAsync(cancellationToken);
    }
}
