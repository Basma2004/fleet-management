using System.Text;
using System.Text.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;

namespace Fleet.GpsTrackingService.Infrastructure.Mqtt;

public class MqttSubscriberService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MqttOptions _options;
    private readonly ILogger<MqttSubscriberService> _logger;

    public MqttSubscriberService(
        IServiceScopeFactory scopeFactory,
        IOptions<MqttOptions> options,
        ILogger<MqttSubscriberService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            if (_logger.IsEnabled(LogLevel.Information))
                _logger.LogInformation("MQTT subscriber is disabled via configuration.");
            return;
        }

        var factory = new MqttFactory();
        using var mqttClient = factory.CreateMqttClient();

        mqttClient.ApplicationMessageReceivedAsync += HandleMessageAsync;

        var optionsBuilder = new MqttClientOptionsBuilder()
            .WithTcpServer(_options.Host, _options.Port)
            .WithClientId($"{_options.ClientId}-{Environment.MachineName}")
            .WithCleanSession(false);

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            optionsBuilder.WithCredentials(_options.Username, _options.Password);
        }

        if (_options.UseTls)
        {
            optionsBuilder.WithTlsOptions(tls => tls.UseTls(true));
        }

        var clientOptions = optionsBuilder.Build();

        var reconnectDelay = TimeSpan.FromSeconds(Math.Max(1, _options.ReconnectDelaySeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!mqttClient.IsConnected)
                {
                    if (_logger.IsEnabled(LogLevel.Information))
                        _logger.LogInformation("Connecting to MQTT broker at {Host}:{Port}...", _options.Host, _options.Port);

                    await mqttClient.ConnectAsync(clientOptions, stoppingToken);

                    await mqttClient.SubscribeAsync(new MqttTopicFilterBuilder()
                        .WithTopic("fleet/+/vehicle/+/gps")
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                        .Build(), stoppingToken);

                    await mqttClient.SubscribeAsync(new MqttTopicFilterBuilder()
                        .WithTopic("fleet/+/vehicle/+/telemetry")
                        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
                        .Build(), stoppingToken);

                    if (_logger.IsEnabled(LogLevel.Information))
                        _logger.LogInformation("Connected to MQTT broker and subscribed to GPS and telemetry topics.");
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (MqttCommunicationException ex)
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                    _logger.LogWarning(ex, "MQTT broker unreachable at {Host}:{Port}. Retrying in {Delay}s...",
                        _options.Host, _options.Port, reconnectDelay.TotalSeconds);
            }
            catch (Exception ex)
            {
                if (_logger.IsEnabled(LogLevel.Error))
                    _logger.LogError(ex, "Unexpected MQTT connection error. Retrying in {Delay}s...",
                        reconnectDelay.TotalSeconds);
            }

            try
            {
                await Task.Delay(reconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        if (mqttClient.IsConnected)
        {
            await mqttClient.DisconnectAsync(cancellationToken: CancellationToken.None);
        }
    }

    private async Task HandleMessageAsync(MqttApplicationMessageReceivedEventArgs args)
    {
        // Expected topic format: fleet/{tenantId}/vehicle/{vehicleId}/{gps|telemetry}
        var topic = args.ApplicationMessage.Topic;
        var topicParts = topic.Split('/');
        if (topicParts.Length != 5)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Ignoring MQTT message with invalid topic format: {Topic}", topic);
            return;
        }

        if (!Guid.TryParse(topicParts[1], out var tenantId) ||
            !Guid.TryParse(topicParts[3], out var vehicleIdFromTopic))
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Ignoring MQTT message with non-GUID tenantId or vehicleId in topic: {Topic}", topic);
            return;
        }

        var topicType = topicParts[4];
        var payloadSegment = args.ApplicationMessage.PayloadSegment;
        if (payloadSegment.Count > _options.MaxPayloadBytes)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Rejecting oversized MQTT payload ({Size} bytes) on topic {Topic}", payloadSegment.Count, topic);
            return;
        }

        var payload = Encoding.UTF8.GetString(payloadSegment);

        try
        {
            using var scope = _scopeFactory.CreateScope();

            if (string.Equals(topicType, "gps", StringComparison.OrdinalIgnoreCase))
            {
                var message = JsonSerializer.Deserialize<GpsPingMessage>(payload, JsonOptions);
                if (message is null)
                {
                    if (_logger.IsEnabled(LogLevel.Warning))
                        _logger.LogWarning("Failed to deserialize GPS payload on topic {Topic}", topic);
                    return;
                }

                // Prevent cross-vehicle / cross-tenant spoofing by binding topic vehicleId to payload vehicleId
                if (!Guid.TryParse(message.VehicleId, out var vehicleIdFromPayload) ||
                    vehicleIdFromPayload != vehicleIdFromTopic)
                {
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning(
                            "Rejecting GPS ping on topic {Topic}: payload vehicleId does not match topic vehicleId {TopicVehicleId}",
                            topic, vehicleIdFromTopic);
                    }
                    return;
                }

                var processor = scope.ServiceProvider.GetRequiredService<IGpsPingProcessingService>();
                await processor.ProcessPingAsync(message, tenantId, CancellationToken.None);
            }
            else if (string.Equals(topicType, "telemetry", StringComparison.OrdinalIgnoreCase))
            {
                var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
                await publisher.PublishAsync(
                    new TelemetryReceived(tenantId, vehicleIdFromTopic, payload, DateTimeOffset.UtcNow),
                    CancellationToken.None);
            }
        }
        catch (JsonException ex)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning(ex, "Malformed JSON payload received on MQTT topic {Topic}", topic);
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
                _logger.LogError(ex, "Error processing MQTT message on topic {Topic}", topic);
        }
    }
}
