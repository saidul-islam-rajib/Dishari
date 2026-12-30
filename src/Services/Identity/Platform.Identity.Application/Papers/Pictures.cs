using Platform.Application;
using Platform.Domain;
using Platform.Identity.Domain.Papers;

namespace Platform.Identity.Application.Papers;

public sealed record PictureKept(Guid Id);

public sealed record KeepPicture(Guid Id, byte[] Content) : ICommand<PictureKept>
{
    public const int LargestBytes = 4 * 1024 * 1024;

    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class KeepPictureHandler(
    IPaperStore papers, ISettings settings, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<KeepPicture, PictureKept>
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<PictureKept>> HandleAsync(KeepPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;

        if (PictureFormats.Find(request.Content) is not { } format)
        {
            return new Error(PaperErrorCodes.NotAPicture, ErrorKind.Invalid);
        }

        var id = new PaperPictureId(request.Id);

        if (await papers.FindPictureAsync(id, cancellationToken) is { } known)
        {
            return known.AccountId == account
                ? new PictureKept(request.Id)
                : new Error(PaperErrorCodes.UnknownPicture, ErrorKind.NotFound, "id");
        }

        var now = clock.GetUtcNow();
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(IdentitySettings.PicturesADay);

        if (await papers.CountPicturesAsync(account, now - _counted, cancellationToken) >= most)
        {
            return new Error(PaperErrorCodes.TooManyPictures, ErrorKind.Limited);
        }

        papers.Add(new PaperPicture(id, account, format, personalData.ProtectBytes(request.Content), now));
        return new PictureKept(request.Id);
    }
}

public sealed record PictureView(string Format, byte[] Content);

public sealed record ViewOwnPicture(Guid Id) : IQuery<PictureView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ViewOwnPictureHandler(IPaperStore papers, IPersonalData personalData, ICurrentUser user)
    : IRequestHandler<ViewOwnPicture, PictureView>
{
    public async Task<Result<PictureView>> HandleAsync(ViewOwnPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await papers.FindPictureAsync(new PaperPictureId(request.Id), cancellationToken) is { } picture
            && picture.AccountId == user.AccountId
                ? new PictureView(picture.Format, personalData.RevealBytes(picture.Content))
                : new Error(PaperErrorCodes.UnknownPicture, ErrorKind.NotFound, "id");
    }
}
