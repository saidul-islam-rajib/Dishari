using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Ratings;

public enum RatedPerson
{
    Both,
    Customer,
    Rider,
}

public sealed record RatingChoice(string Key, RatedPerson About, bool IsPraise = false, bool IsTheirFault = false, bool IsAboutSafety = false)
{
    public bool Fits(TripPerson person) =>
        About == RatedPerson.Both || About == (person == TripPerson.Rider ? RatedPerson.Rider : RatedPerson.Customer);
}
