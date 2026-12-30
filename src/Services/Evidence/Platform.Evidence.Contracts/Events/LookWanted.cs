namespace Platform.Evidence.Contracts.Events;

public sealed record LookWanted(Guid UploadId, LookingModel Model);

public sealed record LookingModel(
    int Number,
    string FileKey,
    string Sha256,
    int Side,
    IReadOnlyList<double> Mean,
    IReadOnlyList<double> Deviation,
    IReadOnlyList<string> Dangers,
    IReadOnlyList<string> Lookalikes,
    double Level);
