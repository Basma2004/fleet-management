using System.Text.Json;

namespace Fleet.GpsTrackingService.Application.DTOs;

public record GeofenceResponse(
    Guid Id,
    string Name,
    JsonElement Boundary,
    bool Active,
    DateTimeOffset CreatedAt);
