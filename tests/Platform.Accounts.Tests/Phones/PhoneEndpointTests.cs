using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application.Phones;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Tests.Running;
using Platform.Testing;

namespace Platform.Accounts.Tests.Phones;

public sealed class PhoneEndpointTests(AccountsApp app) : IClassFixture<AccountsApp>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_same_phone_keeps_its_identity_after_a_network_change_and_an_update()
    {
        var phone = PhoneSamples.Create();

        var first = await (await SendAsync(phone, "198.51.100.1")).ReadAsync<RegisteredPhone>();
        var second = await (await SendAsync(phone with { AppVersion = "1.1.0" }, "203.0.113.9")).ReadAsync<RegisteredPhone>();

        second.ShouldBe(first);
        var stored = await FindAsync(first.PhoneId);
        stored.AppVersion.ShouldBe("1.1.0");
        stored.LastSeenAt.ShouldBeGreaterThan(stored.FirstSeenAt);
    }

    [Fact]
    public async Task Phones_that_share_a_network_and_a_reinstalled_app_are_different_phones()
    {
        var first = await (await SendAsync(PhoneSamples.Create(), "198.51.100.1")).ReadAsync<RegisteredPhone>();
        var second = await (await SendAsync(PhoneSamples.Create(), "198.51.100.1")).ReadAsync<RegisteredPhone>();

        second.PhoneId.ShouldNotBe(first.PhoneId);
    }

    [Fact]
    public async Task A_copied_install_id_does_not_open_the_phone()
    {
        var phone = PhoneSamples.Create();
        await SendAsync(phone);

        var copied = await SendAsync(phone with { Secret = PhoneSamples.Secret() });
        var otherSystem = await SendAsync(phone with { System = PhoneSystem.IPhone });

        copied.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await copied.ReadCodesAsync()).ShouldBe([PhoneErrorCodes.InstallIdInUse]);
        otherSystem.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Every_wrong_field_is_named()
    {
        var response = await SendAsync(new RegisterPhone("copy", null, PhoneSystem.Android, "one"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadCodesAsync()).ShouldBe(
            [PhoneErrorCodes.WrongInstallId, PhoneErrorCodes.WrongSecret, PhoneErrorCodes.WrongAppVersion]);
    }

    [Fact]
    public async Task Neither_the_secret_nor_a_network_address_is_stored()
    {
        var phone = PhoneSamples.Create();
        var registered = await (await SendAsync(phone, "198.51.100.77")).ReadAsync<RegisteredPhone>();

        var row = await app.ReadAsync(context => context.Database
            .SqlQuery<string>($"select to_jsonb(phones)::text as \"Value\" from phones where id = {registered.PhoneId}")
            .SingleAsync(Token));

        row.ShouldNotContain(phone.Secret!);
        row.ShouldNotContain("198.51.100.77");
    }

    [Fact]
    public async Task Registering_twice_at_once_leaves_one_phone()
    {
        var phone = PhoneSamples.Create();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SendAsync(phone)));

        responses.ShouldAllBe(response =>
            response.StatusCode == HttpStatusCode.OK || response.StatusCode == HttpStatusCode.Conflict);
        (await SendAsync(phone)).EnsureSuccessStatusCode();
        var installId = Guid.Parse(phone.InstallId!);
        (await app.ReadAsync(context => context.Phones.CountAsync(stored => stored.InstallId == installId, Token)))
            .ShouldBe(1);
    }

    private async Task<HttpResponseMessage> SendAsync(RegisterPhone phone, string? address = null)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address);
        return await client.PostAsJsonAsync("/phones", phone, AccountsApp.Format, Token);
    }

    private Task<Phone> FindAsync(Guid id) =>
        app.ReadAsync(context => context.Phones.SingleAsync(phone => phone.Id == new PhoneId(id), Token));
}
