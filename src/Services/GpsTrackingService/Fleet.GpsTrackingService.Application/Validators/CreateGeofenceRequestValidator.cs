using System.Text.Json;
using FluentValidation;
using Fleet.GpsTrackingService.Application.DTOs;

namespace Fleet.GpsTrackingService.Application.Validators;

public class CreateGeofenceRequestValidator : AbstractValidator<CreateGeofenceRequest>
{
    public CreateGeofenceRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Geofence name is required.")
            .MaximumLength(200).WithMessage("Geofence name must not exceed 200 characters.");

        RuleFor(x => x.Boundary)
            .Must(b => b.ValueKind == JsonValueKind.Object)
            .WithMessage("Boundary must be a valid GeoJSON polygon object.");
    }
}
