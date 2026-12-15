using System.Text.Json;
using System.Text.Json.Serialization;
using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Application.Services;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;

namespace Fleet.FuelService.Infrastructure.Mqtt;

/// <summary>
/// Subscribes to MQTT topic fleet/{tenantId}/vehicle/{vehicleId}/obd and ingests readings.
/// </summary>
public sealed class ObdMqttConsumer : IDisposable
{
    private readonly IMqttClient _mqttClient;
    private readonly ObdIngestionService _ingestionService;
    private readonly ILogger<ObdMqttConsumer> _logger;
    private readonly MqttOptions _options;
    private readonly FuelServiceConfig _config;

    public ObdMqttConsumer(
        ObdIngestionService ingestionService,
        ILogger<ObdMqttConsumer> logger,
        MqttOptions options,
        FuelServiceConfig config)
    {
        _ingestionService = ingestionService;
        _logger = logger;
        _options = options;
        _config = config;
        _mqttClient = new MqttFactory().CreateMqttClient();
        _mqttClient.ApplicationMessageReceivedAsync += OnMessageAsync;
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        var optionsBuilder = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId($"fuel-service-{Guid.NewGuid():N}")
            .WithCleanSession();

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            optionsBuilder.WithCredentials(_options.Username, _options.Password);
        }

        if (_options.UseTls)
        {
            optionsBuilder.WithTlsOptions(tls => tls.UseTls(true));
        }

        await _mqttClient.ConnectAsync(optionsBuilder.Build(), ct);
        await _mqttClient.SubscribeAsync("fleet/+/vehicle/+/obd", cancellationToken: ct);
        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("OBD MQTT consumer connected to {Host}:{Port}", _options.Host, _options.Port);
    }

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        try
        {
            var topic = args.ApplicationMessage.Topic;
            var parts = topic.Split('/');
            // fleet/{tenantId}/vehicle/{vehicleId}/obd
            if (parts.Length != 5) return;
            if (!Guid.TryParse(parts[1], out var tenantId)) return;
            if (!Guid.TryParse(parts[3], out var vehicleId)) return;

            var payload = args.ApplicationMessage.PayloadSegment;
            if (payload.Count > _options.MaxPayloadBytes)
            {
                _logger.LogWarning("Rejecting oversized OBD MQTT payload ({Size} bytes) on topic {Topic}", payload.Count, topic);
                return;
            }

            var json = JsonSerializer.Deserialize<ObdMqttPayload>(payload);
            if (json is null) return;

            var config = _config;
            var cmd = new IngestObdReadingCommand(
               ReadingId: json.ReadingId,
               TenantVehicleId: vehicleId,
               TenantId: tenantId,
               Ts: json.Ts,
               DistanceKm: json.DistanceKm,
               AvgSpeed: json.AvgSpeed,
               IdleRatio: json.IdleRatio,
               LoadFactor: json.LoadFactor,
               AmbientTemp: json.AmbientTemp,
               HarshEvents: json.HarshEvents,
               Lp100: json.Lp100,
               ParkedDropL: json.ParkedDropL,
               FuelUsedL: json.FuelUsedL,
               DeviceVehicleId: json.DeviceVehicleId);

            var result = await _ingestionService.IngestAsync(cmd, config);
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("MQTT reading {ReadingId} ingested, {AlertCount} alerts", cmd.ReadingId, result.AlertIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process MQTT OBD message");
        }
    }

    public void Dispose() => _mqttClient.Dispose();

    private sealed class ObdMqttPayload
    {
        [JsonPropertyName("reading_id")]
        public int ReadingId { get; set; }

        [JsonPropertyName("device_vehicle_id")]
        public int? DeviceVehicleId { get; set; }

        [JsonPropertyName("ts")]
        public DateTimeOffset Ts { get; set; }

        [JsonPropertyName("distance_km")]
        public double DistanceKm { get; set; }

        [JsonPropertyName("avg_speed")]
        public double AvgSpeed { get; set; }

        [JsonPropertyName("idle_ratio")]
        public double IdleRatio { get; set; }

        [JsonPropertyName("load_factor")]
        public double LoadFactor { get; set; }

        [JsonPropertyName("ambient_temp")]
        public double AmbientTemp { get; set; }

        [JsonPropertyName("harsh_events")]
        public int HarshEvents { get; set; }

        [JsonPropertyName("lp100")]
        public double Lp100 { get; set; }

        [JsonPropertyName("parked_drop_l")]
        public double ParkedDropL { get; set; }

        [JsonPropertyName("fuel_used_l")]
        public double FuelUsedL { get; set; }
    }
}

public class MqttOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1883;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public bool UseTls { get; set; }
    public int MaxPayloadBytes { get; set; } = 65_536;
}
