using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Training;

public interface ITrainingStore
{
    Task<TrainingPicture?> FindAsync(TrainingPictureId id, CancellationToken cancellationToken);

    Task<Report?> FindReportOfAsync(Guid fileId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoadSquare>> OpenSquaresAsync(IReadOnlyCollection<RoadSquare> chosen, CancellationToken cancellationToken);

    Task ForgetAsync(Guid senderId, CancellationToken cancellationToken);

    void Add(TrainingPicture picture);
}
