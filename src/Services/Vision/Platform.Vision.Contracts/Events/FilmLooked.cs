namespace Platform.Vision.Contracts.Events;

public sealed record FilmLooked(
    Guid UploadId, int Model, string LookedBy, int Width, int Height, IReadOnlyList<FilmLook> Looks);

public sealed record FilmLook(long AtMs, IReadOnlyList<SeenThing> Finds);

public sealed record SeenThing(string Type, double Certainty, double Left, double Top, double Width, double Height);
