using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.People;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.WorkPhotos;
using Platform.Identity.Infrastructure.Persistence;

namespace Platform.Identity.Infrastructure.OwnParts;

internal sealed class IdentityParts(IdentityContext context, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(Person), typeof(RiderProfile), typeof(Vehicle), typeof(Paper), typeof(PaperPicture), typeof(WorkPhoto)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderProfileId(accountId);
        var personId = new PersonId(accountId);
        var workPhotoId = new WorkPhotoId(accountId);
        return new Dictionary<string, object>
        {
            ["riderAccount"] = (await context.RiderProfiles.AsNoTracking()
                    .Where(profile => profile.Id == id)
                    .ToListAsync(cancellationToken))
                .Select(profile => new
                {
                    profile.City,
                    profile.InvitedBy,
                    profile.State,
                    profile.OpenedAt,
                    profile.LessonPassedAt,
                    profile.SentAt,
                    profile.DecidedAt,
                    profile.Reason,
                }),
            ["person"] = (await context.People.AsNoTracking()
                    .Where(person => person.Id == personId)
                    .ToListAsync(cancellationToken))
                .Select(person => new { Name = personalData.Reveal(person.NameContent), person.IsWoman }),
            ["vehicles"] = (await context.Vehicles.AsNoTracking()
                    .Where(vehicle => vehicle.AccountId == accountId)
                    .OrderBy(vehicle => vehicle.AddedAt)
                    .ToListAsync(cancellationToken))
                .Select(vehicle => new
                {
                    vehicle.Kind,
                    vehicle.Brand,
                    vehicle.Model,
                    vehicle.Color,
                    vehicle.Year,
                    Plate = personalData.Reveal(vehicle.PlateContent),
                    vehicle.IsOwn,
                    vehicle.AddedAt,
                }),
            ["papers"] = (await context.Papers.AsNoTracking()
                    .Where(paper => paper.AccountId == accountId)
                    .OrderBy(paper => paper.GivenAt)
                    .ToListAsync(cancellationToken))
                .Select(paper => new
                {
                    paper.Kind,
                    paper.State,
                    Number = paper.NumberContent is null ? null : personalData.Reveal(paper.NumberContent),
                    paper.LastDay,
                    paper.GivenAt,
                    paper.Refusal,
                    paper.Pictures,
                }),
            ["workPhotos"] = await context.WorkPhotos
                .Where(photo => photo.Id == workPhotoId)
                .Select(photo => new
                {
                    photo.State,
                    photo.GoodUntil,
                    photo.AgreedAt,
                    photo.SentAt,
                    photo.Note,
                    photo.Refusal,
                    photo.RefusalNote,
                    photo.DecidedAt,
                    photo.OffReason,
                })
                .ToListAsync(cancellationToken),
            ["paperPictures"] = await context.PaperPictures
                .Where(picture => picture.AccountId == accountId)
                .OrderBy(picture => picture.KeptAt)
                .Select(picture => new { Id = picture.Id.Value, picture.Format, picture.KeptAt })
                .ToListAsync(cancellationToken),
        };
    }
}
