using FluentValidation;
using Platform.Application;

namespace Platform.Dangers.Catalog;

public sealed record PlaceInput(double? Latitude, double? Longitude);

public sealed record DangerInput
{
    public string? Type { get; init; }

    public PlaceInput? Place { get; init; }

    public int? Direction { get; init; }

    public RoadLane? Lane { get; init; }

    public RoadKind Road { get; init; }

    public RoadHeight Height { get; init; }

    public bool NearOtherRoad { get; init; }

    public DangerSize? Size { get; init; }

    public DangerLevel? ChosenLevel { get; init; }

    public DangerSource Source { get; init; }

    public string? Note { get; init; }

    public DangerDetails ToDetails() => new()
    {
        Type = Type!,
        Place = Dangers.Place.Create(Place!.Latitude!.Value, Place.Longitude!.Value),
        Direction = Direction,
        Lane = Lane,
        Road = Road,
        Height = Height,
        NearOtherRoad = NearOtherRoad,
        Size = Size,
        ChosenLevel = ChosenLevel,
        Source = Source,
        Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim(),
    };
}

public sealed class DangerInputValidator : AbstractValidator<DangerInput>
{
    public DangerInputValidator()
    {
        RuleFor(input => input.Type).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(input => input.Place).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(input => input.Place!.Latitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(input => input.Place is not null);
        RuleFor(input => input.Place!.Longitude).NotNull().WithErrorCode(RequestErrorCodes.Required)
            .When(input => input.Place is not null);
        RuleFor(input => input.Lane).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(input => input.Road).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(input => input.Height).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(input => input.ChosenLevel).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(input => input.Source).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}
