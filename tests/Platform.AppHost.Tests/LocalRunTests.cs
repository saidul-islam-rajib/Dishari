using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Reflection;
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Platform.AppHost.Tests;

public sealed class LocalRunTests
{
    private static readonly TimeSpan _startLimit = TimeSpan.FromMinutes(3);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task One_start_runs_every_service_from_the_working_copy()
    {
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync<LocalOptions>(
            [
                $"--Local:GatewayPort={FindFreePort()}",
                $"--Local:ExtraCertificates={Environment.GetEnvironmentVariable("EXTRA_CERTIFICATES")}",
            ],
            Token);
        await using var app = await builder.BuildAsync(Token);
        await app.StartAsync(Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("gateway", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("accounts", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("live", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("evidence", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("support", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("identity", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("payments", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("rides", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("tracking", Token).WaitAsync(_startLimit, Token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("vision", Token).WaitAsync(_startLimit, Token);
        var expected = SourceCheck.ReadOwnSource();

        foreach (var service in new[] { "gateway", "accounts", "live", "evidence", "support", "identity", "rides", "tracking", "payments", "vision" })
        {
            using var client = app.CreateHttpClient(service, "http");
            var version = await client.GetFromJsonAsync<Dictionary<string, string>>("/version", Token);
            version!["source"].ShouldBe(expected);
        }

        using var phone = app.CreateHttpClient("gateway", "http");
        (await phone.GetStringAsync("/api/accounts/settings", Token)).ShouldContain("gateway.phone_requests");
        (await phone.GetStringAsync("/any/page", Token)).ShouldContain("/src/main.tsx");
    }

    [Fact]
    public async Task A_busy_port_gives_a_clear_message()
    {
        using var other = new TcpListener(IPAddress.Loopback, 0);
        other.Start();
        var port = ((IPEndPoint)other.LocalEndpoint).Port;
        using var process = Process.Start(new ProcessStartInfo("dotnet", [typeof(SourceCheck).Assembly.Location, $"--Local:GatewayPort={port}"])
        {
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(typeof(SourceCheck).Assembly.Location),
        })!;

        var message = await process.StandardError.ReadToEndAsync(Token);
        await process.WaitForExitAsync(Token);

        process.ExitCode.ShouldBe(1);
        message.ShouldContain($"Port {port} for GatewayPort is already in use.");
    }

    [Theory]
    [InlineData("""{ "source": "new" }""", true)]
    [InlineData("""{ "source": "old" }""", false)]
    [InlineData("""{ "other": "new" }""", false)]
    public async Task An_old_copy_is_refused(string version, bool latest)
    {
        using var handler = new FixedResponse(version);
        using var client = new HttpClient(handler);

        var problem = await new SourceCheck(client, "new").FindProblemAsync("accounts", new Uri("http://accounts"), Token);

        (problem is null).ShouldBe(latest);
        problem?.ShouldContain("accounts runs");
    }

    [Fact]
    public async Task A_changed_file_changes_the_reported_source()
    {
        var root = typeof(LocalRunTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryRoot").Value!;
        var folder = Directory.CreateTempSubdirectory().FullName;

        try
        {
            await RunAsync("git", folder, "init", "--quiet");
            File.Copy(Path.Combine(root, "Directory.Build.targets"), Path.Combine(folder, "Directory.Build.targets"));
            await File.WriteAllTextAsync(Path.Combine(folder, ".gitignore"), "obj/\nbin/\n", Token);
            await File.WriteAllTextAsync(Path.Combine(folder, "App.csproj"), Project, Token);
            await File.WriteAllTextAsync(Path.Combine(folder, "note.txt"), "one", Token);

            var first = await ReadSourceAsync(folder);
            var same = await ReadSourceAsync(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "note.txt"), "two", Token);
            var changed = await ReadSourceAsync(folder);

            first.Length.ShouldBe(40);
            same.ShouldBe(first);
            changed.ShouldNotBe(first);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private const string Project = """
        <Project Sdk="Microsoft.NET.Sdk.Web">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <RepositoryRoot>$(MSBuildProjectDirectory)</RepositoryRoot>
          </PropertyGroup>
        </Project>
        """;

    private static async Task<string> ReadSourceAsync(string folder) =>
        (await RunAsync("dotnet", folder, "msbuild", "-target:ReadSourceTree", "-getProperty:SourceTree")).Trim();

    private static async Task<string> RunAsync(string program, string folder, params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
        })!;
        var output = await process.StandardOutput.ReadToEndAsync(Token);
        await process.WaitForExitAsync(Token);
        process.ExitCode.ShouldBe(0, output);
        return output;
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class FixedResponse(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }
}
