using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Audit;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Audit;

public sealed class SharedAuditTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Actions_of_another_service_arrive_once_even_when_this_one_was_off()
    {
        var by = Guid.CreateVersion7();
        var added = Create(by, "holes.add");
        var refused = Create(by, "holes.change", RequestErrorCodes.NotAllowed);
        var holesDatabase = await HolesService.CreateDatabaseAsync(containers, Token);
        await using var holes = await HolesService.StartAsync(containers.Kafka, holesDatabase, "holes-audit", Token);
        await holes.RecordAsync(added, separately: false, Token);
        await holes.RecordAsync(added, separately: false, Token);
        await holes.RecordAsync(refused, separately: true, Token);

        await using var app = new AccountsApp(containers);
        using var admin = app.SignIn(Permissions.ViewAudit);
        Page<AuditRecordView>? found = null;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                found = await (await admin.GetAsync($"/admin/audit?by={by}", Token)).ReadAsync<Page<AuditRecordView>>();
                return found.Items.Count == 2;
            },
            Token)).ShouldBeTrue(string.Join(", ", found!.Items));

        found.Items.Select(record => record.Action).ShouldBe(["holes.add", "holes.change"], ignoreOrder: true);
        found.Items.Single(record => record.Action == "holes.change").Failures.ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    private static AuditRecord Create(Guid by, string action, params string[] failures) =>
        new(Guid.CreateVersion7(), DateTimeOffset.UtcNow, by, action, "place", "Test", failures);
}
