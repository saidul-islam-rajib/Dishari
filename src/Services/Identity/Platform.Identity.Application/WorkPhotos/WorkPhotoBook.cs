using Platform.Application;
using Platform.Domain;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.WorkPhotos;

namespace Platform.Identity.Application.WorkPhotos;

public sealed record WorkPhotoRules(bool IsNeeded, int EveryDays, int EarlyDays, DateOnly Today)
{
    public DateOnly NextDay => Today.AddDays(EveryDays);
}

public sealed class WorkPhotoBook(IWorkPhotoStore photos, ISettings settings, LocalCalendar calendar, TimeProvider clock)
{
    public async Task<WorkPhotoRules> ReadRulesAsync(CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        return new WorkPhotoRules(
            values.Switch(IdentitySettings.WorkPhotosNeeded),
            values.WholeNumber(IdentitySettings.WorkPhotoEveryDays),
            values.WholeNumber(IdentitySettings.WorkPhotoEarlyDays),
            clock.GetDate(calendar.Zone));
    }

    public async Task<WorkPhoto?> FindNeededAsync(Guid accountId, CancellationToken cancellationToken) =>
        (await ReadRulesAsync(cancellationToken)).IsNeeded
        && await photos.FindAsync(accountId, cancellationToken) is { IsOff: false } photo
            ? photo
            : null;

    public async Task<DateOnly?> KeepAsync(RiderProfile rider, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rider);
        var rules = await ReadRulesAsync(cancellationToken);
        var photo = await photos.FindAsync(rider.AccountId, cancellationToken);

        if (!rules.IsNeeded)
        {
            if (photo is { IsOff: false })
            {
                await DropAsync(photo, cancellationToken);
            }

            return null;
        }

        if (photo is null)
        {
            photo = new WorkPhoto(new WorkPhotoId(rider.AccountId), rules.NextDay);
            photos.Add(photo);
        }

        return photo.IsOff ? null : photo.GoodUntil;
    }

    private async Task DropAsync(WorkPhoto photo, CancellationToken cancellationToken)
    {
        if (photo.PictureId is { } picture)
        {
            await photos.RemovePictureAsync(picture, cancellationToken);
        }

        photos.Remove(photo);
    }
}
