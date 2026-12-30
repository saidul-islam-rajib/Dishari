using Platform.Payments.Infrastructure.Pretend;

namespace Platform.Payments.Api.Pretend;

public sealed record PretendView(long Paisa, string Way, bool IsOpen);

public sealed record PretendPlay(PretendDeed Deed);

internal static class PretendEndpoints
{
    private const string Path = "/pretend/{number:guid}";

    public static void MapPretend(this WebApplication app)
    {
        if (app.Services.GetService<IPretendCompany>() is not { } company)
        {
            return;
        }

        app.MapGet(Path, async (Guid number, CancellationToken token) =>
            await company.FindAsync(number, token) is { IsIn: true } payment
                ? Results.Ok(new PretendView(payment.Asked, payment.Way, payment.AnsweredAt is null))
                : Results.NotFound());
        app.MapPost(Path, async (Guid number, PretendPlay play, CancellationToken token) =>
            await company.PlayAsync(number, play.Deed, token) ? Results.NoContent() : Results.NotFound());
    }
}
