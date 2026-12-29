using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Platform.Application;
using Platform.Domain;
using Platform.ServiceDefaults;
using Platform.ServiceDefaults.Http;

namespace Platform.Gateway.Tests;

public sealed record ReadParcel(Guid Id) : IQuery<ParcelView>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed record ParcelView(Guid Id, string State);

public sealed class ReadParcelHandler : IRequestHandler<ReadParcel, ParcelView>
{
    public Task<Result<ParcelView>> HandleAsync(ReadParcel request, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new ParcelView(request.Id, "waiting")));
}

internal sealed class NewServiceRights : IPermissionChecker
{
    public Task<bool> IsAllowedAsync(Guid accountId, string permission, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}

internal sealed class NewServiceWork : IUnitOfWork
{
    public Task<Result<TResponse>> ExecuteAsync<TResponse>(
        Func<CancellationToken, Task<Result<TResponse>>> work,
        bool keepChangesOnFailure,
        CancellationToken cancellationToken) => work(cancellationToken);
}

internal sealed class NewService : IAsyncDisposable
{
    public const string Name = "parcels";

    private readonly WebApplication _app;

    private NewService(WebApplication app) => _app = app;

    public string Address => _app.Urls.Single();

    public static async Task<NewService> StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddServiceDefaults(typeof(NewService).Assembly);
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddUseCases(typeof(NewService).Assembly);
        builder.Services.AddSingleton<IPermissionChecker, NewServiceRights>();
        builder.Services.AddSingleton<IUnitOfWork, NewServiceWork>();
        var app = builder.Build();
        app.UseServiceDefaults();
        app.MapQuery<ReadParcel, ParcelView>("/parcels/{id:guid}");
        await app.StartAsync(cancellationToken);
        return new NewService(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}
