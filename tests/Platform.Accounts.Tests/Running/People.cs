using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Roles;

namespace Platform.Accounts.Tests.Running;

public sealed record Person(Guest Guest, Tokens Tokens, HttpClient Client)
{
    public Guid Account => Tokens.Account;
}

internal static class People
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<Person> SignUpAsync(this AccountsApp app, string? number = null)
    {
        var guest = await Guest.CreateAsync(app);
        var tokens = await (await guest.SignUpAsync(number ?? Guest.NewNumber())).ReadTokensAsync();
        return new Person(guest, tokens, tokens.Use(app));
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
        return person;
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
