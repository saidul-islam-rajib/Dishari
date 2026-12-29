using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Live.Domain.Dangers;

namespace Platform.Live.Application.HoleMap;

public sealed record ReadHoleMap : IQuery<HoleMapIndex>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadHoleMapHandler(HoleMapReader map) : IRequestHandler<ReadHoleMap, HoleMapIndex>
{
    public async Task<Result<HoleMapIndex>> HandleAsync(ReadHoleMap request, CancellationToken cancellationToken) =>
        (await map.ReadAsync(cancellationToken)).Index;
}

public sealed record ReadMapCells(string? Keys) : IQuery<IReadOnlyList<MapCellCopy>>
{
    private const char Separator = ',';

    public static AccessRule Access => AccessRule.Anyone;

    public IReadOnlyList<string> List =>
        (Keys ?? string.Empty).Split(Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed class ReadMapCellsValidator : AbstractValidator<ReadMapCells>
{
    public ReadMapCellsValidator(DangerRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        RuleFor(request => request.Keys).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.List.Count).LessThanOrEqualTo(rules.Limits.MaximumCells)
            .WithErrorCode(RequestErrorCodes.OutOfRange)
            .OverridePropertyName(nameof(ReadMapCells.Keys));
    }
}

public sealed class ReadMapCellsHandler(HoleMapReader map) : IRequestHandler<ReadMapCells, IReadOnlyList<MapCellCopy>>
{
    public async Task<Result<IReadOnlyList<MapCellCopy>>> HandleAsync(
        ReadMapCells request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Result.Success((await map.ReadAsync(cancellationToken)).Find(request.List));
    }
}
