using Platform.Evidence.Domain.Visits;

namespace Platform.Evidence.Application.Visits;

public interface IVisitStore
{
    Task WaitForTurnAsync(Guid visitorId, CancellationToken cancellationToken);

    Task<Visit?> FindAsync(VisitId id, CancellationToken cancellationToken);

    Task<Visit?> FindOfFileAsync(Guid visitorId, Guid fileId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Visit>> ListProvenAsync(Guid holeId, Guid? after, int size, CancellationToken cancellationToken);

    Task ForgetAsync(Guid visitorId, CancellationToken cancellationToken);

    void Add(Visit visit);
}
