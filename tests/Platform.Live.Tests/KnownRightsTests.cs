using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Access;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Live.Application.Access;
using Platform.Live.Infrastructure.Persistence;
using Platform.Live.Tests.Running;

namespace Platform.Live.Tests;

public sealed class KnownRightsTests(LiveApp app) : IClassFixture<LiveApp>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_the_newest_rights_count_whatever_the_order_of_arrival()
    {
        var owner = Guid.NewGuid();
        var rafi = Guid.NewGuid();
        (await IsAllowedAsync(owner)).ShouldBeFalse();
        var older = new StaffRightsChanged(10, [new HeldRole(true, [], [owner]), new HeldRole(false, [Permissions.ViewDangers], [rafi])]);
        var newer = new StaffRightsChanged(11, [new HeldRole(true, [], [owner])]);

        await KeepAsync(older);
        (await IsAllowedAsync(owner)).ShouldBeTrue();
        (await IsAllowedAsync(rafi)).ShouldBeTrue();
        (await IsAllowedAsync(rafi, Permissions.ChangeDangers)).ShouldBeFalse();
        (await ListAllowedAsync(Permissions.ViewDangers)).ShouldBe([owner, rafi]);
        (await ListAllowedAsync(Permissions.ChangeDangers)).ShouldBe([owner]);

        await KeepAsync(newer);
        await KeepAsync(older);
        await KeepAsync(newer);

        (await IsAllowedAsync(owner)).ShouldBeTrue();
        (await IsAllowedAsync(rafi)).ShouldBeFalse();
    }

    [Fact]
    public async Task A_closed_session_stays_closed_until_its_pass_has_long_ended()
    {
        var closed = Guid.NewGuid();
        var old = Guid.NewGuid();
        await KeepAsync(new SessionClosed(closed, Guid.NewGuid(), DateTimeOffset.UtcNow));
        await KeepAsync(new SessionClosed(closed, Guid.NewGuid(), DateTimeOffset.UtcNow));
        await KeepAsync(new SessionClosed(old, Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-3)));

        (await IsOpenAsync(closed)).ShouldBeFalse();
        (await IsOpenAsync(Guid.NewGuid())).ShouldBeTrue();
        (await app.UseAsync(services => services.GetRequiredService<LiveContext>().Set<EndedSession>().CountAsync(Token))).ShouldBe(1);
    }

    private Task KeepAsync(StaffRightsChanged change) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownRights>().KeepAsync(change, Token);
        return true;
    });

    private Task KeepAsync(SessionClosed closed) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<IKnownRights>().KeepAsync(closed, Token);
        return true;
    });

    private Task<bool> IsAllowedAsync(Guid account, string permission = Permissions.ViewDangers) => app.UseAsync(services =>
        services.GetRequiredService<IPermissionChecker>().IsAllowedAsync(account, permission, Token));

    private Task<IReadOnlyList<Guid>> ListAllowedAsync(string permission) => app.UseAsync(services =>
        services.GetRequiredService<IStaffFinder>().ListAllowedAsync(permission, Token));

    private Task<bool> IsOpenAsync(Guid session) => app.UseAsync(services =>
        services.GetRequiredService<IOpenSessions>().IsOpenAsync(session, Token));
}
