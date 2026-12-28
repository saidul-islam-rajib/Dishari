using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Accounts.Tests.Phones;
using Platform.Application;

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

    public Task<HttpResponseMessage> AskAsync(string? number, CodeChannel? channel = null, string? language = "en") =>
        Client.PostAsJsonAsync("/codes", new RequestCode(Phone, number, channel, language), AccountsApp.Format, Token);

    public Task<HttpResponseMessage> ResendAsync(Guid request, CodeChannel? channel = null) =>
        Client.PostAsJsonAsync("/codes/resend", new ResendCode(Phone, request, channel), AccountsApp.Format, Token);

    public async Task<Guid> RequestAsync(string number) =>
        (await (await AskAsync(number)).ReadAsync<CodeRequestView>()).RequestId;

    public Task<HttpResponseMessage> ConfirmAsync(Guid request, string? code, string? name = "Salma") =>
        Client.PostAsJsonAsync("/codes/confirm", new ConfirmCode(Phone, request, code, name), AccountsApp.Format, Token);

    public Task<string> ReadCodeAsync(Guid request) => app.UseAsync(async services =>
    {
        var content = await services.GetRequiredService<AccountsContext>().CodeRequests
            .Where(stored => stored.Id == new CodeRequestId(request))
            .Select(stored => stored.CodeContent)
            .SingleAsync(Token);
        return services.GetRequiredService<IPersonalData>().Reveal(content);
    });

    public async Task<HttpResponseMessage> SignUpAsync(string number, string? name = "Salma")
    {
        var request = await RequestAsync(number);
        return await ConfirmAsync(request, await ReadCodeAsync(request), name);
    }
}
