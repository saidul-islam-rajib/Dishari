using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Application.Routes;

public interface IMapCompany
{
    Task<IReadOnlyList<Route>> FindAsync(IReadOnlyList<Place> stops, RoadUser user, CancellationToken cancellationToken);
}

public sealed class RouteFinder(IMapCompany map)
{
    public async Task<Result<IReadOnlyList<Route>>> FindAsync(
        IReadOnlyList<Place> stops, RoadUser user, CancellationToken cancellationToken)
    {
        IReadOnlyList<Route> found;

        try
        {
            found = await map.FindAsync(stops, user, cancellationToken);
        }
        catch (Exception failure) when (failure is HttpRequestException or TimeoutException
            || (failure is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return new Error(RouteErrorCodes.NoAnswer, ErrorKind.Unavailable);
        }

        return found.Count == 0
            ? new Error(RouteErrorCodes.NoWay, ErrorKind.Invalid)
            : Result.Success<IReadOnlyList<Route>>([.. found.OrderBy(route => route.Seconds)]);
    }
}
