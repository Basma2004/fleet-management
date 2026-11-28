using FluentValidation;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Domain.Enums;

namespace Fleet.DriverService.Application.Validators;

public class ChangeDriverStatusRequestValidator : AbstractValidator<ChangeDriverStatusRequest>
{
    public ChangeDriverStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Status is required.")
            .Must(BeAValidStatus)
            .WithMessage("Invalid status. Valid values are: Available, OnTrip, OffDuty, Unavailable.");
    }

    private static bool BeAValidStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status) || int.TryParse(status, out _))
            return false;

        return Enum.TryParse<DriverStatus>(status, ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed);
    }
}
