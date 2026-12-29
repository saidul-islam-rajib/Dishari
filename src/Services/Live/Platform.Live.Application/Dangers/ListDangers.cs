using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.Dangers;

public sealed record ListDangers(
    string? Type,
    DangerState? State,
    bool? Ended,
    double? South,
    double? West,
    double? North,
    double? East,
    Guid? After,
    int? Size) : IQuery<Page<DangerView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);

    public MapBox? Box => South is { } south && West is { } west && North is { } north && East is { } east
        ? new MapBox(south, west, north, east)
        : null;
}

public sealed class ListDangersValidator : AbstractValidator<ListDangers>
{
    public ListDangersValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.South).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(request => request.Box is null
                && (request.South ?? request.West ?? request.North ?? request.East) is not null);
    }
}

public sealed class ListDangersHandler(IDangerStore dangers, DangerViewers viewers, TimeProvider clock)
    : IRequestHandler<ListDangers, Page<DangerView>>
{
    public async Task<Result<Page<DangerView>>> HandleAsync(ListDangers request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var found = await dangers.ListAsync(
            new DangerFilter(request.Type, request.State ?? DangerState.Active, request.Ended == true, clock.GetUtcNow(), request.Box),
            request.After,
            size + 1,
            cancellationToken);
        var viewer = await viewers.CreateAsync(cancellationToken);
        return found.Select(viewer.Show).ToPage(size);
    }
}

public sealed record ReadDanger(Guid Id) : IQuery<DangerView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ReadDangerHandler(IDangerStore dangers, DangerViewers viewers, DangerDoubts doubts)
    : IRequestHandler<ReadDanger, DangerView>
{
    public async Task<Result<DangerView>> HandleAsync(ReadDanger request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await dangers.FindAsync(new DangerId(request.Id), cancellationToken) is { } danger
            ? (await doubts.AddAsync([(await viewers.CreateAsync(cancellationToken)).Show(danger)], cancellationToken))[0]
            : new Error(DangerErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
