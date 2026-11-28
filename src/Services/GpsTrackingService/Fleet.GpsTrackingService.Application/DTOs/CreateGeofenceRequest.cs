using System.Text.Json;

namespace Fleet.GpsTrackingService.Application.DTOs;

public record CreateGeofenceRequest(
    string Name,
    JsonElement Boundary);
