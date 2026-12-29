using System.Net;
using Platform.Application;

namespace Platform.Gateway.Tests;

public sealed class NewServiceTests(RedisFixture redis)
{
    [Fact]
    public async Task A_new_service_joins_with_configuration_alone_and_its_stop_harms_no_other()
    {
        var token = TestContext.Current.CancellationToken;
        await using var accounts = new SampleService();
        await accounts.StartAsync(token);
        var parcels = await NewService.StartAsync(token);
        using var gateway = new GatewayApp(accounts, redis.Connection, new()
        {
            ["Gateway:Services:2"] = NewService.Name,
            [$"services:{NewService.Name}:http:0"] = parcels.Address,
        });
        using var client = gateway.CreateFrom();
        var parcel = Guid.NewGuid();
        var path = $"/api/{NewService.Name}/parcels/{parcel}";

        (await client.GetStringAsync(path, token)).ShouldContain(parcel.ToString());
        (await client.GetAsync($"/api/{NewService.Name}/health/ready", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await parcels.DisposeAsync();

        using var off = await client.GetAsync(path, token);
        off.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await off.ReadErrorAsync()).Code.ShouldBe(RequestErrorCodes.ServiceOff);
        (await client.GetStringAsync("/api/accounts/hello", token)).ShouldBe("hello");
    }
}
