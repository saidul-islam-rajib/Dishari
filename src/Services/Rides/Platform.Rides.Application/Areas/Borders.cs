using FluentValidation;
using Platform.Application;
using Platform.Dangers;

namespace Platform.Rides.Application.Areas;

internal static class Borders
{
    private const int FewestCorners = 3;
    private const int MostCorners = 500;

    public static IRuleBuilderOptions<TRequest, IReadOnlyList<Place>?> MustBeBorder<TRequest>(
        this IRuleBuilderInitial<TRequest, IReadOnlyList<Place>?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(corners => corners?.Distinct().Count() >= FewestCorners).WithErrorCode(RequestErrorCodes.Required)
            .Must(corners => corners!.Count <= MostCorners).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(corners => corners!.All(corner => corner?.IsReal == true)).WithErrorCode(RequestErrorCodes.OutOfRange);
}
