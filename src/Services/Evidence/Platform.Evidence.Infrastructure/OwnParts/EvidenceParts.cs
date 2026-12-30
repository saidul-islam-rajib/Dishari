using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Domain.Moves;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Senders;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;
using Platform.Evidence.Domain.Viewing;
using Platform.Evidence.Domain.Visits;
using Platform.Evidence.Domain.Warnings;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.OwnParts;

internal sealed class EvidenceParts(EvidenceContext context) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } =
    [
        typeof(Upload), typeof(Report), typeof(Ride), typeof(Visit), typeof(WrongWarning), typeof(SuddenMove), typeof(MisuseStep),
        typeof(TrainingPicture), typeof(SetPicture), typeof(Sender), typeof(StaffViewer), typeof(ViewedFile),
    ];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken) =>
        new Dictionary<string, object>
        {
            ["files"] = (await context.Uploads.AsNoTracking()
                    .Where(upload => upload.OwnerId == accountId)
                    .OrderBy(upload => upload.StartedAt)
                    .ToListAsync(cancellationToken))
                .Select(upload => new
                {
                    Id = upload.Id.Value,
                    upload.Plan.Kind,
                    upload.Plan.Bytes,
                    upload.State,
                    upload.StartedAt,
                    upload.ReceivedAt,
                    upload.DeletedAt,
                }),
            ["reports"] = (await context.Reports.AsNoTracking()
                    .Where(report => report.ReporterId == accountId)
                    .OrderBy(report => report.SentAt)
                    .ToListAsync(cancellationToken))
                .Select(report => new
                {
                    report.Sighting.Type,
                    report.Sighting.Latitude,
                    report.Sighting.Longitude,
                    report.Sighting.Note,
                    report.Answer,
                    report.Sighting.SeenAt,
                    report.SentAt,
                    report.State,
                    report.Files,
                }),
            ["rides"] = (await context.Rides.AsNoTracking()
                    .Where(ride => ride.CollectorId == accountId)
                    .OrderBy(ride => ride.StartedAt)
                    .ToListAsync(cancellationToken))
                .Select(ride => new { ride.StartedAt, ride.EndedAt, ride.SentAt, ride.VideoIds, ride.Points }),
            ["holeVisits"] = await context.Visits
                .Where(visit => visit.VisitorId == accountId)
                .OrderBy(visit => visit.SeenAt)
                .Select(visit => new { visit.HoleId, visit.Result, visit.Latitude, visit.Longitude, visit.SeenAt, visit.FileId })
                .ToListAsync(cancellationToken),
            ["wrongWarnings"] = await context.WrongWarnings
                .Where(warning => warning.RiderId == accountId)
                .OrderBy(warning => warning.WarnedAt)
                .Select(warning => new { warning.HoleId, warning.WarnedAt, warning.SentAt })
                .ToListAsync(cancellationToken),
            ["suddenMoves"] = await context.SuddenMoves
                .Where(move => move.RiderId == accountId)
                .OrderBy(move => move.Hour)
                .Join(
                    context.SuddenPlaces,
                    move => move.PlaceId,
                    place => place.Id,
                    (move, place) => new { move.Kind, move.Hour, place.Latitude, place.Longitude })
                .ToListAsync(cancellationToken),
            ["steps"] = await context.MisuseSteps
                .Where(step => step.AccountId == accountId)
                .OrderBy(step => step.GivenAt)
                .Select(step => new
                {
                    step.Kind,
                    step.Scope,
                    step.Reason,
                    step.GivenAt,
                    step.EndsAt,
                    step.LiftedAt,
                    step.LiftReason,
                    step.Question,
                    step.AskedAt,
                    step.Reply,
                    step.RepliedAt,
                })
                .ToListAsync(cancellationToken),
            ["trainingPictures"] = await context.TrainingPictures
                .Where(picture => picture.SenderId == accountId)
                .OrderBy(picture => picture.TakenAt)
                .Select(picture => new { picture.Origin, picture.Latitude, picture.Longitude, picture.TakenAt, picture.State })
                .ToListAsync(cancellationToken),
            ["openedFiles"] = await context.ViewedFiles
                .Where(view => view.AccountId == accountId)
                .OrderBy(view => view.ViewedAt)
                .Select(view => new { view.UploadId, view.ViewedAt })
                .ToListAsync(cancellationToken),
        };
}
