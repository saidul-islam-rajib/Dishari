using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Training;

public interface ITrainingStore
{
    Task<TrainingPicture?> FindAsync(TrainingPictureId id, CancellationToken cancellationToken);

    Task WaitForTurnAsync(Guid markerId, CancellationToken cancellationToken);

    Task<TrainingPicture?> FindHeldAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<TrainingPicture?> FindNextAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid markerId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<TrainingPicture>> ListDisputedAsync(Guid? after, int size, CancellationToken cancellationToken);

    Task<Report?> FindReportOfAsync(Guid fileId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoadSquare>> OpenSquaresAsync(IReadOnlyCollection<RoadSquare> chosen, CancellationToken cancellationToken);

    Task ForgetAsync(Guid senderId, CancellationToken cancellationToken);

    void Add(TrainingPicture picture);
}
