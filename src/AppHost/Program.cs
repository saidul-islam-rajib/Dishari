using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Platform.AppHost;

var builder = DistributedApplication.CreateBuilder(args);
var local = builder.Configuration.GetRequiredSection(LocalOptions.Section).Get<LocalOptions>()!;

if (!PortCheck.IsFree(local.GatewayPort))
{
    await Console.Error.WriteLineAsync(PortCheck.Explain(nameof(LocalOptions.GatewayPort), local.GatewayPort));
    return 1;
}

var postgres = builder.AddPostgres("postgres")
    .WithImage(local.DatabaseImage, local.DatabaseTag);
var database = postgres.AddDatabase("accounts-database");
var liveDatabase = postgres.AddDatabase("live-database");
var evidenceDatabase = postgres.AddDatabase("evidence-database");
var kafka = builder.AddKafka("kafka");
var redis = builder.AddRedis("redis");
var evidenceStorageKey = LocalSecrets.CreatePassword();
var storage = builder.AddContainer("storage", local.StorageImage, local.StorageTag)
    .WithBindMount("../../deploy/storage", "/opt/storage", isReadOnly: true)
    .WithEntrypoint("/opt/storage/start.sh")
    .WithEnvironment("EVIDENCE_STORAGE_KEY", evidenceStorageKey)
    .WithEnvironment("VISION_STORAGE_KEY", LocalSecrets.CreatePassword())
    .WithHttpEndpoint(targetPort: 8333, name: "http")
    .WithHttpHealthCheck("/healthz");

var accounts = builder.AddDotnetProject("accounts", "../Services/Accounts/Platform.Accounts.Api/Platform.Accounts.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(database, "database")
    .WithReference(kafka, "kafka")
    .WithNewSecrets(local.OwnerSetupCode)
    .WithEnvironment("Tokens__Issuer", local.GatewayAddress)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WithEnvironment("Messages__Pretend", "true")
    .WaitFor(database)
    .WaitFor(kafka)
    .RequireLatestCode();

var live = builder.AddDotnetProject("live", "../Services/Live/Platform.Live.Api/Platform.Live.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(liveDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(liveDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();

var evidence = builder.AddDotnetProject("evidence", "../Services/Evidence/Platform.Evidence.Api/Platform.Evidence.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(evidenceDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithEnvironment("Storage__Address", storage.GetEndpoint("http"))
    .WithEnvironment("Storage__Key", evidenceStorageKey)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(evidenceDatabase)
    .WaitFor(kafka)
    .WaitFor(storage)
    .RequireLatestCode();

var dashboard = builder.AddViteApp("dashboard", "../../web/admin")
    .WithPnpm()
    .WithHttpHealthCheck("/");

builder.AddDotnetProject("gateway", "../Gateway/Platform.Gateway.csproj")
    .WithHttpEndpoint(port: local.GatewayPort)
    .WithReference(accounts)
    .WithReference(live)
    .WithReference(evidence)
    .WithReference(dashboard)
    .WithReference(redis)
    .WaitFor(accounts)
    .WaitFor(live)
    .WaitFor(evidence)
    .WaitFor(dashboard)
    .WaitFor(redis)
    .RequireLatestCode();

await builder.Build().RunAsync();
return 0;
