using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Agreements;
using Platform.Accounts.Application.SecondLocks;
using Platform.Accounts.Application.Staff;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Tests.Staff;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Running;

public sealed record Person(string Number, Guest Guest, Tokens Tokens, HttpClient Client)
{
    public string? Secret { get; init; }

    public Guid Account => Tokens.Account;
}

internal static class People
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<Person> SignUpAsync(this AccountsApp app, string? number = null)
    {
        var guest = await Guest.CreateAsync(app);
        number ??= Guest.NewNumber();
        var tokens = await (await guest.SignUpAsync(number)).ReadTokensAsync();
        return new Person(number, guest, tokens, tokens.Use(app));
    }

    public static async Task<Person> SignUpByEmailAsync(this AccountsApp app, string? email = null)
    {
        var guest = await Guest.CreateAsync(app);
        email ??= Guest.NewEmail();
        var tokens = await (await guest.SignUpByEmailAsync(email)).ReadTokensAsync();
        return new Person(email, guest, tokens, tokens.Use(app));
    }

    public static async Task<Person> SignUpOwnerAsync(this AccountsApp app)
    {
        var person = await app.SignUpAsync();
        await app.ReadAsync(async context =>
        {
            var owner = await context.Roles.SingleOrDefaultAsync(role => role.IsOwner, Token);

            if (owner is null)
            {
                owner = Role.CreateOwner(new RoleId(Guid.CreateVersion7()), RoleName.Create("Owner").Value);
                context.Add(owner);
            }

            context.Add(owner.Give(new AccountId(person.Account), DateTimeOffset.UtcNow));
            return await context.SaveChangesAsync(Token);
        });
        return await app.JoinAsync(person);
    }

    public static async Task<(string Key, IReadOnlyList<string> SpareCodes)> TurnOnSecondLockAsync(this AccountsApp app, HttpClient client)
    {
        var prepared = await (await client.SendAsync(HttpMethod.Post, "/account/second-lock", new PrepareSecondLock()))
            .ReadAsync<SecondLockKey>();
        var spare = await (await client.SendAsync(
            HttpMethod.Post, "/account/second-lock/on", new TurnOnSecondLock(app.CreateCode(prepared.Key)))).ReadAsync<NewSpareCodes>();
        return (prepared.Key, spare.Codes);
    }

    public static async Task<Person> HireAsync(this AccountsApp app) => await app.JoinAsync(await app.SignUpAsync());

    public static async Task<Person> AcceptAllAsync(this Task<Person> signUp)
    {
        var person = await signUp;
        var agreements = await (await person.Client.GetAsync("/agreements", Token)).ReadAsync<AgreementView[]>();
        GivenAnswer[] answers =
        [
            .. agreements.Select(agreement => new GivenAnswer(
                Guid.CreateVersion7(), agreement.Key, agreement.Version, Accepted: true, "en", DateTimeOffset.UtcNow)),
        ];
        (await person.Client.SendAsync(HttpMethod.Post, "/account/agreements", new GiveAnswers(answers)))
            .EnsureSuccessStatusCode();
        return person;
    }

    public static async Task<Person> JoinAsync(this AccountsApp app, Person person)
    {
        var secret = await app.UseAsync(async services =>
        {
            var created = services.GetRequiredService<ISecondStep>().CreateSecret();
            var context = services.GetRequiredService<AccountsContext>();
            var now = app.Clock.GetUtcNow();
            var member = StaffMember.Invite(
                new StaffId(Guid.CreateVersion7()),
                new AccountId(person.Account),
                StaffSecrets.CreateInvitation(),
                services.GetRequiredService<IPersonalData>().Protect(created),
                now,
                now);
            member.Activate(services.GetRequiredService<IPasswords>().Hash(StaffSamples.Password), [], codeStep: 0);
            context.Add(member);
            await context.SaveChangesAsync(Token);
            return created;
        });
        var tokens = await (await StaffSamples.SignInAsync(
            person.Guest.Client, person.Number, app.CreateCode(secret), phone: person.Guest.Phone)).ReadTokensAsync();
        return person with { Tokens = tokens, Client = tokens.Use(app), Secret = secret };
    }

    public static async Task<HttpResponseMessage> SendAsync<T>(this HttpClient client, HttpMethod method, string path, T body)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = JsonContent.Create(body, options: AccountsApp.Format),
        };
        return await client.SendAsync(request, Token);
    }
}
