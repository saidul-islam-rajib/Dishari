namespace Platform.Evidence.Domain.Reports;

public sealed record ModelFind(int Model, double Certainty, double Chance, double WidthMetres, bool Alone);
