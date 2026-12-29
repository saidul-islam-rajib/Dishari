using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Infrastructure.Sessions;
using Platform.Accounts.Tests.Phones;
using Platform.Application;
using Platform.Testing;

namespace Platform.Accounts.Tests.Running;

public sealed class Guest(AccountsApp app, HttpClient client, PhoneProof phone)
{
    private static int _numbers;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public PhoneProof Phone { get; } = phone;

    public HttpClient Client { get; } = client;

    public static async Task<Guest> CreateAsync(AccountsApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var client = app.CreateClient();
        var phone = PhoneSamples.Create();
        var registered = await (await client.PostAsJsonAsync("/phones", phone, AccountsApp.Format, Token))
            .ReadAsync<RegisteredPhone>();
        return new Guest(app, client, new PhoneProof(registered.PhoneId, phone.Secret));
    }

    public static string NewNumber() => $"+88017{Interlocked.Increment(ref _numbers):D8}";

    public static string NewEmail() => $"rider{Interlocked.Increment(ref _numbers)}@example.com";

    public Task<HttpResponseMessage> AskAsync(string? number, CodeChannel? channel = null, string? language = "en", CodePurpose purpose = CodePurpose.OwnNumber) =>
        Client.PostAsJsonAsync("/codes", new RequestCode(Phone, number, channel, language, purpose), AccountsApp.Format, Token);

    public Task<HttpResponseMessage> AskByEmailAsync(string? email, CodeChannel? channel = null, string? number = null, CodePurpose purpose = CodePurpose.OwnNumber) =>
        Client.PostAsJsonAsync("/codes", new RequestCode(Phone, number, channel, "en", purpose, email), AccountsApp.Format, Token);

    public Task<HttpResponseMessage> ResendAsync(Guid request, CodeChannel? channel = null) =>
        Client.PostAsJsonAsync("/codes/resend", new ResendCode(Phone, request, channel), AccountsApp.Format, Token);

    public async Task<Guid> RequestAsync(string number, CodePurpose purpose = CodePurpose.OwnNumber) =>
        (await (await AskAsync(number, purpose: purpose)).ReadAsync<CodeRequestView>()).RequestId;

    public async Task<HttpResponseMessage> ConfirmAsync(Guid request, string? code, string? name = "Salma", bool notMine = false) =>
        await ExchangeAsync(Client, new Dictionary<string, string?>
        {
            ["grant_type"] = TokenRegistration.PhoneCodeGrant,
            ["phone_id"] = Phone.PhoneId.ToString(),
            ["phone_secret"] = Phone.Secret,
            ["request_id"] = request.ToString(),
            ["code"] = code,
            ["name"] = name,
            ["not_my_account"] = notMine ? "true" : null,
        });

    public static async Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshToken) =>
        await ExchangeAsync(client, new Dictionary<string, string?>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
        });

    public static async Task<HttpResponseMessage> ExchangeAsync(HttpClient client, Dictionary<string, string?> form)
    {
        using var content = new FormUrlEncodedContent(form.Where(field => field.Value is not null));
        return await client.PostAsync($"/{TokenRegistration.TokenPath}", content, Token);
    }

    public Task<string> ReadCodeAsync(Guid request) => app.UseAsync(async services =>
    {
        var content = await services.GetRequiredService<AccountsContext>().CodeRequests
            .Where(stored => stored.Id == new CodeRequestId(request))
            .Select(stored => stored.CodeContent)
            .SingleAsync(Token);
        return services.GetRequiredService<IPersonalData>().Reveal(content);
    });

    public async Task<HttpResponseMessage> SignUpByEmailAsync(string email, string? name = "Salma", bool notMine = false)
    {
        var request = (await (await AskByEmailAsync(email)).ReadAsync<CodeRequestView>()).RequestId;
        return await ConfirmAsync(request, await ReadCodeAsync(request), name, notMine);
    }

    public async Task<HttpResponseMessage> SignUpAsync(string number, string? name = "Salma", bool notMine = false)
    {
        var request = await RequestAsync(number);
        return await ConfirmAsync(request, await ReadCodeAsync(request), name, notMine);
    }
}
