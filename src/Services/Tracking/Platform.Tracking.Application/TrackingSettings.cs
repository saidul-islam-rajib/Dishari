namespace Platform.Tracking.Application;

public static class TrackingSettings
{
    public const string FreshSeconds = "places.fresh_seconds";
    public const string MostNearby = "places.most_nearby";
    public const string SendSeconds = "places.send_seconds";
    public const string LastKnownSeconds = "places.last_known_seconds";
    public const string HighestKmh = "places.highest_kmh";
    public const string WorstAccuracy = "places.worst_accuracy_metres";
    public const string RoadAgainSeconds = "meeting.road_again_seconds";
    public const string OffRoadMetres = "meeting.off_road_metres";
    public const string ArriveMetres = "meeting.arrive_metres";
    public const string NearMetres = "meeting.near_metres";
    public const string StillMetres = "meeting.still_metres";
    public const string StandingSeconds = "meeting.standing_seconds";
    public const string WrongWayMetres = "meeting.wrong_way_metres";
    public const string AwayMetres = "meeting.away_metres";
    public const string FarMetres = "meeting.far_metres";
    public const string GoodAccuracy = "meeting.good_accuracy_metres";
    public const string AwayTimes = "meeting.away_times";
    public const string PathPartPoints = "paths.part_points";
    public const string PathDays = "paths.keep_days";
    public const string MostLinks = "rides.most_links";
}
