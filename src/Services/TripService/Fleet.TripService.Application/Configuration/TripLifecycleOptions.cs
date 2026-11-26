namespace Fleet.TripService.Application.Configuration;

public class TripLifecycleOptions
{
    public const string SectionName = "TripLifecycle";

    public double MovementSpeedThresholdKph { get; set; } = 5.0;
    public TimeSpan ScheduledStartGraceWindow { get; set; } = TimeSpan.FromMinutes(30);
    public double ArrivalRadiusMeters { get; set; } = 250.0;
    public int ScheduledArrivalIgnitionOffMinutes { get; set; } = 5;
    public int ScheduledArrivalIgnitionOnMinutes { get; set; } = 15;
    public int AutoTripIdleCompleteMinutes { get; set; } = 15;
    public int AutoTripIdleIgnitionOnCompleteMinutes { get; set; } = 30;
}
