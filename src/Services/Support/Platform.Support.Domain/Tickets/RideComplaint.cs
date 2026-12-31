namespace Platform.Support.Domain.Tickets;

public enum ComplaintBy
{
    Both,
    Customer,
    Rider,
}

public sealed record ComplaintChoice(string Key, ComplaintBy By, bool IsSerious = false)
{
    public bool Fits(bool isRider) => By == ComplaintBy.Both || By == (isRider ? ComplaintBy.Rider : ComplaintBy.Customer);
}

public sealed record RideComplaint(Guid TripId, string Complaint, bool IsSerious, Guid? OtherId);
