namespace Fleet.FuelService.Domain.Enums;

public enum AlertType
{
    PossibleFuelLoss,
    HighConsumption,
    DrivingBehavior,
    SensorCheck
}

public enum AlertSeverity
{
    Low,
    Medium,
    High
}

public enum AlertStatus
{
    New,
    UnderReview,
    Confirmed,
    Dismissed
}
