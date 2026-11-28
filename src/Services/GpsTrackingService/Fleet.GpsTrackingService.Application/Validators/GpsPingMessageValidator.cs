using FluentValidation;
using Fleet.GpsTrackingService.Application.DTOs;

namespace Fleet.GpsTrackingService.Application.Validators;

public class GpsPingMessageValidator : AbstractValidator<GpsPingMessage>
{
    public GpsPingMessageValidator()
    {
        RuleFor(x => x.MessageId)
            .NotEmpty().WithMessage("MessageId is required.");

        RuleFor(x => x.VehicleId)
            .NotEmpty().WithMessage("VehicleId is required.")
            .Must(id => Guid.TryParse(id, out _)).WithMessage("VehicleId must be a valid GUID.");

        RuleFor(x => x.Lat)
            .InclusiveBetween(-90.0, 90.0).WithMessage("Latitude must be between -90 and 90.");

        RuleFor(x => x.Lon)
            .InclusiveBetween(-180.0, 180.0).WithMessage("Longitude must be between -180 and 180.");

        RuleFor(x => x.Timestamp)
            .Must(ts => ts <= DateTimeOffset.UtcNow.AddMinutes(5))
            .WithMessage("Timestamp cannot be more than 5 minutes in the future.");

        RuleFor(x => x.SpeedKph)
            .InclusiveBetween(0f, 500f)
            .When(x => x.SpeedKph.HasValue)
            .WithMessage("SpeedKph must be between 0 and 500.");

        RuleFor(x => x.Heading)
            .InclusiveBetween(0f, 360f)
            .When(x => x.Heading.HasValue)
            .WithMessage("Heading must be between 0 and 360.");

        RuleFor(x => x.OdometerKm)
            .GreaterThanOrEqualTo(0f)
            .When(x => x.OdometerKm.HasValue)
            .WithMessage("OdometerKm cannot be negative.");
    }
}
