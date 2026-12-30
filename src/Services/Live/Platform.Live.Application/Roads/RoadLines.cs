using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Roads;

public sealed record RoadLineView(
    Guid Id,
    RoadKind Road,
    RoadHeight Height,
    IReadOnlyList<Place> Points,
    RoadLanes? Lanes,
    int Rides,
    DateTimeOffset LearnedAt,
    int Version,
    string? Name)
{
    public static RoadLineView From(RoadLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return new RoadLineView(line.Id.Value, line.Road, line.Height, line.Points, line.Lanes, line.Rides, line.LearnedAt, line.Version, line.Name);
    }
}

public sealed record ListRoadLines : IQuery<IReadOnlyList<RoadLineView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListRoadLinesHandler(IRoadStore roads) : IRequestHandler<ListRoadLines, IReadOnlyList<RoadLineView>>
{
    public async Task<Result<IReadOnlyList<RoadLineView>>> HandleAsync(
        ListRoadLines request,
        CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<RoadLineView>>(
            [.. (await roads.ListAsync(cancellationToken)).Select(RoadLineView.From)]);
}

public sealed record ReadLaneScore : IQuery<LaneScore>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ReadLaneScoreHandler(IRoadStore roads) : IRequestHandler<ReadLaneScore, LaneScore>
{
    public async Task<Result<LaneScore>> HandleAsync(ReadLaneScore request, CancellationToken cancellationToken) =>
        await roads.SumLanesAsync(cancellationToken);
}

public sealed record RemoveRoadLine(Guid Id, int Version, string? Reason) : ICommand<RoadLineView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRoads);

    public AuditSubject Audit => new("roads.remove", Id.ToString(), Reason);
}

public sealed class RemoveRoadLineHandler(IRoadStore roads) : IRequestHandler<RemoveRoadLine, RoadLineView>
{
    public async Task<Result<RoadLineView>> HandleAsync(RemoveRoadLine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await roads.FindSameAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<RoadLineView>(found.Errors);
        }

        roads.Remove(found.Value);
        return RoadLineView.From(found.Value);
    }
}

public sealed record NameRoadLine(Guid Id, int Version, string? Name, string? Reason) : ICommand<RoadLineView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRoads);

    public AuditSubject Audit => new("roads.name", Id.ToString(), Reason);
}

public sealed class NameRoadLineValidator : AbstractValidator<NameRoadLine>
{
    public const int LongestName = 80;

    public NameRoadLineValidator() =>
        RuleFor(request => request.Name).MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class NameRoadLineHandler(IRoadStore roads) : IRequestHandler<NameRoadLine, RoadLineView>
{
    public async Task<Result<RoadLineView>> HandleAsync(NameRoadLine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await roads.FindSameAsync(request.Id, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<RoadLineView>(found.Errors);
        }

        found.Value.Rename(request.Name);
        return RoadLineView.From(found.Value);
    }
}

internal static class RoadSearch
{
    public static async Task<Result<RoadLine>> FindSameAsync(
        this IRoadStore roads, Guid id, int version, CancellationToken cancellationToken)
    {
        var line = id == Guid.Empty ? null : await roads.FindAsync(new RoadLineId(id), cancellationToken);
        return line switch
        {
            null => new Error(RoadErrorCodes.Unknown, ErrorKind.NotFound, "id"),
            _ when line.Version != version => new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict),
            _ => line,
        };
    }
}
