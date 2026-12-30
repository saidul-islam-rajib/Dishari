using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Ages;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Memberships;
using Platform.Accounts.Application.PersonalParts;
using Platform.Accounts.Application.QuickKeys;
using Platform.Accounts.Application.Recoveries;
using Platform.Accounts.Application.RideNumbers;
using Platform.Accounts.Application.Roles;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Tests.Running;
using Platform.Application;
using Platform.Domain;
using Platform.Persistence;
using Platform.Testing;

namespace Platform.Accounts.Tests.PersonalParts;

public sealed class OwnDataTests(AccountsApp app, Containers containers) : IClassFixture<AccountsApp>
{
    private const string Path = "/account/data";
    private const string Reason = "Test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_download_is_one_file_with_every_part()
    {
        var nila = await CreateFullAsync(app);
        await app.BlockAsync(nila.Account);

        using var response = await nila.Client.GetAsync(Path, Token);

        response.Content.Headers.ContentDisposition!.FileName.ShouldBe("my-data.json");
        var parts = (await response.ReadAsync<JsonElement>()).GetProperty("parts");
        parts.GetProperty("account").GetProperty("number").GetString().ShouldBe(nila.Number);
        parts.GetProperty("account").GetProperty("name").GetString().ShouldBe("Salma");

        foreach (var part in parts.EnumerateObject().Where(part => part.Name != "account"))
        {
            part.Value.GetArrayLength().ShouldBeGreaterThan(0, part.Name);
        }
    }

    [Fact]
    public async Task Somebody_with_an_email_sees_and_deletes_everything_with_a_code_by_email()
    {
        var person = await app.SignUpByEmailAsync();
        var parts = (await (await person.Client.GetAsync(Path, Token)).ReadAsync<JsonElement>()).GetProperty("parts");
        parts.GetProperty("account").GetProperty("email").GetString().ShouldBe(person.Number);
        parts.GetProperty("account").GetProperty("number").ValueKind.ShouldBe(JsonValueKind.Null);
        parts.GetProperty("codes").GetArrayLength().ShouldBe(1);

        var other = (await (await person.Guest.AskByEmailAsync(Guest.NewEmail())).ReadAsync<CodeRequestView>()).RequestId;
        (await (await SendAsync(person, other, await person.Guest.ReadCodeAsync(other))).ReadCodesAsync())
            .ShouldBe([CodeErrorCodes.UnknownRequest]);

        var own = (await (await person.Guest.AskByEmailAsync(person.Number)).ReadAsync<CodeRequestView>()).RequestId;
        (await SendAsync(person, own, await person.Guest.ReadCodeAsync(own))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await app.ReadAsync(context => context.CodeRequests
            .Where(request => request.Id == new CodeRequestId(own))
            .Select(request => request.ContactContent.Length)
            .SingleAsync(Token))).ShouldBe(0);
        (await app.ReadAsync(context => context.Accounts.CountAsync(
            account => account.Id == new AccountId(person.Account), Token))).ShouldBe(0);
    }

    [Fact]
    public async Task Every_place_that_names_a_person_belongs_to_a_part()
    {
        await app.UseAsync(services =>
        {
            var covered = services.GetServices<IPersonalPart>().Select(part => part.Entity).ToArray();
            services.GetRequiredService<Infrastructure.Persistence.AccountsContext>().Model.GetEntityTypes()
                .Where(entity => entity.GetProperties()
                    .Any(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(AccountId)))
                .Select(entity => entity.ClrType)
                .ShouldAllBe(entity => covered.Contains(entity));
            return Task.FromResult(true);
        });
    }

    [Fact]
    public async Task Nothing_personal_is_left_after_deletion()
    {
        await using var own = new AccountsApp(containers);
        await own.SignUpOwnerAsync();
        var karim = await CreateFullAsync(own);

        (await DeleteAsync(karim)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await karim.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Guest.RefreshAsync(karim.Guest.Client, karim.Tokens.Refresh)).IsSuccessStatusCode.ShouldBeFalse();
        (await FindMentionsAsync(own, karim.Account.ToString())).ShouldBe(["audit_records"]);
        (await own.ReadAsync(context => context.CodeRequests.CountAsync(
            request => request.ContactContent.Length > 0 && request.PhoneId == new Domain.Phones.PhoneId(karim.Guest.Phone.PhoneId),
            Token))).ShouldBe(0);
        (await own.ReadAsync(context => context.Recoveries.CountAsync(Token))).ShouldBe(0);
        (await own.ReadAsync(context => context.Roles.SingleAsync(role => !role.IsOwner, Token))).People.ShouldBe(0);
    }

    [Fact]
    public async Task Only_the_protected_number_of_a_blocked_person_stays()
    {
        await using var own = new AccountsApp(containers);
        var karim = await own.SignUpAsync();
        await own.BlockAsync(karim.Account);
        (await DeleteAsync(karim)).EnsureSuccessStatusCode();
        (await FindMentionsAsync(own, karim.Account.ToString())).ShouldBe(["blocked_contacts"]);

        await own.BlockAsync(karim.Account, blocked: false);
        (await FindMentionsAsync(own, karim.Account.ToString())).ShouldNotContain("blocked_contacts");
    }

    [Fact]
    public async Task Signing_up_again_starts_empty()
    {
        var karim = await app.SignUpAsync().AcceptAllAsync();
        (await DeleteAsync(karim)).EnsureSuccessStatusCode();

        var again = await app.SignUpAsync(karim.Number);

        again.Account.ShouldNotBe(karim.Account);
        var parts = (await (await again.Client.GetAsync(Path, Token)).ReadAsync<JsonElement>()).GetProperty("parts");
        parts.GetProperty("agreements").GetArrayLength().ShouldBe(0);
        parts.GetProperty("sessions").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Two_deletions_and_downloads_at_once_delete_once()
    {
        var karim = await app.SignUpAsync();
        var (request, code) = await AskAsync(karim);

        var downloads = Enumerable.Range(0, 5).Select(_ => karim.Client.GetAsync(Path, Token)).ToArray();
        var deletions = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => SendAsync(karim, request, code)));
        var downloaded = await Task.WhenAll(downloads);

        deletions.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        deletions.ShouldAllBe(response => (int)response.StatusCode < 500);
        downloaded.ShouldAllBe(response => response.StatusCode == HttpStatusCode.OK
            || response.StatusCode == HttpStatusCode.Unauthorized);
        (await karim.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Deletion_needs_a_right_code_sent_to_the_own_number()
    {
        var karim = await app.SignUpAsync();
        var (request, code) = await AskAsync(karim);
        var wrong = code == "111111" ? "222222" : "111111";
        (await (await SendAsync(karim, request, wrong)).ReadCodesAsync()).ShouldBe([CodeErrorCodes.Wrong]);

        var other = await karim.Guest.RequestAsync(Guest.NewNumber());
        (await (await SendAsync(karim, other, await karim.Guest.ReadCodeAsync(other))).ReadCodesAsync())
            .ShouldBe([CodeErrorCodes.UnknownRequest]);

        (await karim.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var guest = app.CreateClient();
        (await guest.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_last_owner_cannot_leave_everyone_without_an_owner()
    {
        await using var own = new AccountsApp(containers);
        var owner = await own.SignUpOwnerAsync();
        var role = await GiveRoleAsync(owner, owner, "Extra");

        (await (await DeleteAsync(owner)).ReadCodesAsync()).ShouldBe([RoleErrorCodes.LastOwner]);

        (await own.ReadAsync(context => context.Roles.SingleAsync(stored => stored.Id == new RoleId(role), Token)))
            .People.ShouldBe(1);
        (await owner.Client.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Old_codes_and_recoveries_are_cleaned()
    {
        await using var own = new AccountsApp(containers);
        var karim = await CreateFullAsync(own);
        var cleaning = own.Services.GetRequiredService<CleaningService>();

        await cleaning.RunOnceAsync(Token);
        (await own.ReadAsync(context => context.CodeRequests.CountAsync(Token))).ShouldBeGreaterThan(0);
        (await own.ReadAsync(context => context.Recoveries.CountAsync(Token))).ShouldBe(1);

        own.Clock.Move(TimeSpan.FromDays(2));
        await cleaning.RunOnceAsync(Token);
        (await own.ReadAsync(context => context.CodeRequests.CountAsync(Token))).ShouldBe(0);
        (await own.ReadAsync(context => context.Recoveries.CountAsync(Token))).ShouldBe(1);

        own.Clock.Move(TimeSpan.FromDays(120));
        await cleaning.RunOnceAsync(Token);
        (await own.ReadAsync(context => context.Recoveries.CountAsync(Token))).ShouldBe(0);
        (await own.ReadAsync(context => context.Accounts.CountAsync(
            account => account.Id == new AccountId(karim.Account), Token))).ShouldBe(1);
    }

    [Fact]
    public async Task An_invitation_record_names_the_person_only_by_id()
    {
        var owner = await app.SignUpOwnerAsync();

        var invited = await (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/staff", new InviteStaff("Rafi", Guest.NewNumber(), Reason))).ReadAsync<Invitation>();

        var target = invited.AccountId.ToString();
        (await app.ReadAsync(context => context.AuditRecords.SingleAsync(record => record.Target == target, Token)))
            .Action.ShouldBe("staff.invite");
    }

    private static async Task<Person> CreateFullAsync(AccountsApp app)
    {
        var owner = await app.SignUpOwnerAsync();
        var person = await app.HireAsync().AcceptAllAsync();
        await GiveRoleAsync(owner, person, $"Role {person.Number}");
        await app.ChangeSettingAsync(AccountSettings.OpenTypes, "courier");
        (await person.Client.SendAsync(HttpMethod.Post, "/account/types", new AskForType("courier"))).EnsureSuccessStatusCode();
        (await person.Client.SendAsync(HttpMethod.Post, "/account/age", new StateAge(new DateOnly(1990, 1, 1)))).EnsureSuccessStatusCode();
        await app.TurnOnSecondLockAsync(person.Client);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        (await person.Client.SendAsync(
            HttpMethod.Post, "/quick-keys", new KeepQuickKey(person.Guest.Phone, key.ExportSubjectPublicKeyInfo()))).EnsureSuccessStatusCode();
        await app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                await services.GetRequiredService<RideMeetingNews>().BeginAsync(
                    new MetOnRide(Guid.CreateVersion7(), person.Account, Guid.CreateVersion7()), app.Clock.GetUtcNow(), token);
                return Result.Success(true);
            },
            keepChangesOnFailure: false,
            Token));
        var other = await Guest.CreateAsync(app);
        var code = await other.RequestAsync(Guest.NewNumber());
        (await other.Client.SendAsync(
            HttpMethod.Post,
            "/recoveries",
            new RequestRecovery(other.Phone, code, await other.ReadCodeAsync(code), person.Number, "Salma", null)))
            .EnsureSuccessStatusCode();
        (await Eventually.IsTrueAsync(
            async () => (await (await person.Client.GetAsync("/account/messages", Token)).ReadAsync<JsonElement>()).GetArrayLength() > 0,
            Token)).ShouldBeTrue();
        return person;
    }

    private static async Task<Guid> GiveRoleAsync(Person owner, Person to, string name)
    {
        var role = await (await owner.Client.SendAsync(
            HttpMethod.Post, "/admin/roles", new CreateRole(name, [Permissions.ViewSettings], Reason))).ReadAsync<RoleView>();
        (await owner.Client.SendAsync(HttpMethod.Post, "/admin/roles/give", new GiveRole(role.Id, to.Account, Reason)))
            .EnsureSuccessStatusCode();
        (await to.Client.SendAsync(HttpMethod.Post, "/admin/roles", new CreateRole(string.Empty, [], Reason))).Dispose();
        return role.Id;
    }

    private static async Task<(Guid Request, string Code)> AskAsync(Person person)
    {
        var request = await person.Guest.RequestAsync(person.Number);
        return (request, await person.Guest.ReadCodeAsync(request));
    }

    private static async Task<HttpResponseMessage> DeleteAsync(Person person)
    {
        var (request, code) = await AskAsync(person);
        return await SendAsync(person, request, code);
    }

    private static Task<HttpResponseMessage> SendAsync(Person person, Guid request, string code) =>
        person.Client.SendAsync(HttpMethod.Post, $"{Path}/delete", new DeleteOwnData(person.Guest.Phone, request, code));

    private static async Task<string[]> FindMentionsAsync(AccountsApp app, string text)
    {
        await using var connection = new NpgsqlConnection(app.Database);
        await connection.OpenAsync(Token);
        var tables = new List<string>();
        await using (var list = new NpgsqlCommand(
            "select quote_ident(table_schema) || '.' || quote_ident(table_name), table_name from information_schema.tables where table_type = 'BASE TABLE' and table_schema not in ('pg_catalog', 'information_schema')",
            connection))
        await using (var reader = await list.ExecuteReaderAsync(Token))
        {
            while (await reader.ReadAsync(Token))
            {
                tables.Add(reader.GetString(0));
            }
        }

        var mentions = new List<string>();

        foreach (var table in tables)
        {
            await using var count = new NpgsqlCommand($"select count(*) from {table} t where t::text like '%' || $1 || '%'", connection);
            count.Parameters.Add(new NpgsqlParameter { Value = text });

            if ((long)(await count.ExecuteScalarAsync(Token))! > 0)
            {
                mentions.Add(table.Split('.')[1]);
            }
        }

        return [.. mentions];
    }
}
