using Microsoft.Extensions.DependencyInjection;
using Platform.Domain;

namespace Platform.Application;

public interface IOwnParts
{
    IReadOnlyCollection<Type> Entities { get; }

    Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record OwnParts(DateTimeOffset MadeAt, IReadOnlyDictionary<string, object> Parts);

public sealed record ReadOwnParts : IQuery<OwnParts>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnPartsHandler(IOwnParts parts, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadOwnParts, OwnParts>
{
    public async Task<Result<OwnParts>> HandleAsync(ReadOwnParts request, CancellationToken cancellationToken) =>
        new OwnParts(clock.GetUtcNow(), await parts.ReadAsync(user.AccountId!.Value, cancellationToken));
}

public static class OwnPartRegistration
{
    public static IServiceCollection AddOwnParts<TParts>(this IServiceCollection services)
        where TParts : class, IOwnParts =>
        services
            .AddScoped<IOwnParts, TParts>()
            .AddScoped<IRequestHandler<ReadOwnParts, OwnParts>, ReadOwnPartsHandler>();
}
