namespace Fleet.GpsTrackingService.Infrastructure.Mqtt;

public class MqttOptions
{
    public const string SectionName = "Mqtt";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1883;
    public string ClientId { get; set; } = "gps-tracking-service";
    public bool Enabled { get; set; } = true;
    public int ReconnectDelaySeconds { get; set; } = 5;
}
