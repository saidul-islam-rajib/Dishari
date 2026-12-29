using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record DangerPoint(Guid Id, string Type, double Latitude, double Longitude, bool Warns, int Version);

public sealed record ListDangerPoints(string? Type, DangerState? State, bool? Ended) : IQuery<IReadOnlyList<DangerPoint>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListDangerPointsValidator : AbstractValidator<ListDangerPoints>
{
    public ListDangerPointsValidator() =>
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
}

public sealed class ListDangerPointsHandler(IDangerStore dangers, DangerViewers viewers, TimeProvider clock)
    : IRequestHandler<ListDangerPoints, IReadOnlyList<DangerPoint>>
{
    public async Task<Result<IReadOnlyList<DangerPoint>>> HandleAsync(
        ListDangerPoints request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await dangers.ListAsync(
            new DangerFilter(
                request.Type, request.State ?? DangerState.Active, request.Ended == true, clock.GetUtcNow(), null),
            null,
            int.MaxValue,
            cancellationToken);
        var viewer = await viewers.CreateAsync(cancellationToken);
        return Result.Success<IReadOnlyList<DangerPoint>>(
        [
            .. found.Select(danger => new DangerPoint(
                danger.Id.Value,
                danger.Type,
                danger.Latitude,
                danger.Longitude,
                viewer.Warns(danger),
                danger.Version)),
        ]);
    }
}
