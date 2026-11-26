using Fleet.TripService.Application.DTOs;
using FluentValidation;

namespace Fleet.TripService.Application.Validators;

public class CreateTripRequestValidator : AbstractValidator<CreateTripRequest>
{
    public CreateTripRequestValidator()
    {
        RuleFor(x => x.Origin).NotNull().WithMessage("Origin is required.");
        When(x => x.Origin is not null, () =>
        {
            RuleFor(x => x.Origin.Lat).InclusiveBetween(-90.0, 90.0).WithMessage("Origin latitude must be between -90 and 90.");
            RuleFor(x => x.Origin.Lon).InclusiveBetween(-180.0, 180.0).WithMessage("Origin longitude must be between -180 and 180.");
        });

        RuleFor(x => x.Destination).NotNull().WithMessage("Destination is required.");
        When(x => x.Destination is not null, () =>
        {
            RuleFor(x => x.Destination.Lat).InclusiveBetween(-90.0, 90.0).WithMessage("Destination latitude must be between -90 and 90.");
            RuleFor(x => x.Destination.Lon).InclusiveBetween(-180.0, 180.0).WithMessage("Destination longitude must be between -180 and 180.");
        });

        RuleFor(x => x.PlannedEnd)
            .GreaterThan(x => x.PlannedStart)
            .WithMessage("PlannedEnd must be later than PlannedStart.");
    }
}
