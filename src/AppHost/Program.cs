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
var supportDatabase = postgres.AddDatabase("support-database");
var identityDatabase = postgres.AddDatabase("identity-database");
var ridesDatabase = postgres.AddDatabase("rides-database");
var trackingDatabase = postgres.AddDatabase("tracking-database");
var paymentsDatabase = postgres.AddDatabase("payments-database");
var talkDatabase = postgres.AddDatabase("talk-database");
var kafka = builder.AddKafka("kafka");
var redis = builder.AddRedis("redis");
var places = builder.AddRedis("places");
var trackingCallKey = LocalSecrets.CreatePassword();
var supportCallKey = LocalSecrets.CreatePassword();
var evidenceStorageKey = LocalSecrets.CreatePassword();
var visionStorageKey = LocalSecrets.CreatePassword();
var storage = builder.AddContainer("storage", local.StorageImage, local.StorageTag)
    .WithBindMount("../../deploy/storage", "/opt/storage", isReadOnly: true)
    .WithEntrypoint("/opt/storage/start.sh")
    .WithEnvironment("EVIDENCE_STORAGE_KEY", evidenceStorageKey)
    .WithEnvironment("VISION_STORAGE_KEY", visionStorageKey)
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

var support = builder.AddDotnetProject("support", "../Services/Support/Platform.Support.Api/Platform.Support.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(supportDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithNewDataKeys()
    .WithEnvironment("Contacts__StopPage", $"{local.GatewayAddress}/stop-contact")
    .WithEnvironment("Contacts__RidePage", $"{local.GatewayAddress}/ride")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WithEnvironment("Messages__Pretend", "true")
    .WaitFor(supportDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();

var identity = builder.AddDotnetProject("identity", "../Services/Identity/Platform.Identity.Api/Platform.Identity.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(identityDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithNewDataKeys()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(identityDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();

var payments = builder.AddDotnetProject("payments", "../Services/Payments/Platform.Payments.Api/Platform.Payments.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(paymentsDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithNewDataKeys()
    .WithEnvironment("Company__Pretend", "true")
    .WithEnvironment("Company__PretendPage", $"{local.GatewayAddress}/pretend-payment/")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(paymentsDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();

var talk = builder.AddDotnetProject("talk", "../Services/Talk/Platform.Talk.Api/Platform.Talk.Api.csproj")
    .WithHttpEndpoint()
    .WithEnvironment("Calls__Pretend", "true")
    .WithEnvironment("Messages__Pretend", "true")
    .WithEnvironment("Notices__Pretend", "true")
    .WithReference(talkDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithNewDataKeys()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(talkDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();

var tracking = builder.AddDotnetProject("tracking", "../Services/Tracking/Platform.Tracking.Api/Platform.Tracking.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(trackingDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(places)
    .WithEnvironment("Inside__Key", trackingCallKey)
    .WithReference(accounts)
    .WithNewDataKeys()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(trackingDatabase)
    .WaitFor(kafka)
    .WaitFor(places)
    .RequireLatestCode();

var rides = builder.AddDotnetProject("rides", "../Services/Rides/Platform.Rides.Api/Platform.Rides.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(ridesDatabase, "database")
    .WithReference(kafka, "kafka")
    .WithReference(accounts)
    .WithReference(tracking)
    .WithEnvironment("Inside__Key", trackingCallKey)
    .WithEnvironment("Inside__Callers__Support", supportCallKey)
    .WithNewDataKeys()
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", Environments.Development)
    .WaitFor(ridesDatabase)
    .WaitFor(kafka)
    .RequireLatestCode();
support.WithReference(rides).WithEnvironment("RideFacts__Key", supportCallKey);
tracking.WithReference(rides).WithEnvironment("Shares__Page", $"{local.GatewayAddress}/ride");

var vision = builder.AddDockerfile("vision", "../Services/Vision")
    .WithBuildArg("SOURCE", SourceCheck.ReadOwnSource())
    .WithHttpEndpoint(targetPort: 8080, name: "http")
    .WithEnvironment("STORAGE__ADDRESS", storage.GetEndpoint("http"))
    .WithEnvironment("STORAGE__KEY", visionStorageKey)
    .WithEnvironment("MESSAGES__ADDRESS", kafka.Resource.InternalEndpoint.Property(EndpointProperty.HostAndPort))
    .WaitFor(kafka)
    .WaitFor(storage)
    .RequireLatestCode();

if (local.ExtraCertificates.Length > 0)
{
    vision.Resource.Annotations.OfType<DockerfileBuildAnnotation>().Single()
        .BuildSecrets["certificates"] = new FileInfo(local.ExtraCertificates);
}

var dashboard = builder.AddViteApp("dashboard", "../../web/admin")
    .WithPnpm()
    .WithHttpHealthCheck("/");

builder.AddDotnetProject("gateway", "../Gateway/Platform.Gateway.csproj")
    .WithHttpEndpoint(port: local.GatewayPort)
    .WithReference(accounts)
    .WithReference(live)
    .WithReference(evidence)
    .WithReference(support)
    .WithReference(identity)
    .WithReference(rides)
    .WithReference(tracking)
    .WithReference(payments)
    .WithReference(talk)
    .WithReference(dashboard)
    .WithReference(redis)
    .WaitFor(accounts)
    .WaitFor(live)
    .WaitFor(evidence)
    .WaitFor(support)
    .WaitFor(identity)
    .WaitFor(rides)
    .WaitFor(tracking)
    .WaitFor(payments)
    .WaitFor(talk)
    .WaitFor(dashboard)
    .WaitFor(redis)
    .RequireLatestCode();

await builder.Build().RunAsync();
return 0;
