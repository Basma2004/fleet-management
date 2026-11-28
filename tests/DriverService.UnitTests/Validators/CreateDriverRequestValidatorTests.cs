using FluentValidation.TestHelper;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Validators;

namespace DriverService.UnitTests.Validators;

public class CreateDriverRequestValidatorTests
{
    private readonly CreateDriverRequestValidator _validator = new();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1));

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveAnyErrors()
    {
        var request = new CreateDriverRequest(
            FullName: "Ahmed Hassan",
            LicenseNumber: "DL-998877",
            LicenseExpiry: FutureExpiry,
            Phone: "+201001234567",
            Email: "ahmed@fleet.com");

        var result = _validator.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WhenOptionalPhoneAndEmailAreNull_ShouldNotHaveAnyErrors()
    {
        var request = new CreateDriverRequest(
            FullName: "Ahmed Hassan",
            LicenseNumber: "DL-998877",
            LicenseExpiry: FutureExpiry,
            Phone: null,
            Email: null);

        var result = _validator.TestValidate(request);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WhenFullNameMissing_ShouldHaveValidationError(string invalidName)
    {
        var request = new CreateDriverRequest(invalidName, "DL-123", FutureExpiry, null, null);

        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.FullName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WhenLicenseNumberMissing_ShouldHaveValidationError(string invalidLicense)
    {
        var request = new CreateDriverRequest("Ahmed Hassan", invalidLicense, FutureExpiry, null, null);

        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.LicenseNumber);
    }

    [Fact]
    public void Validate_WhenLicenseExpiryIsInThePast_ShouldHaveValidationError()
    {
        var pastDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var request = new CreateDriverRequest("Ahmed Hassan", "DL-123", pastDate, null, null);

        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.LicenseExpiry)
            .WithErrorMessage("License is expired; expiry date must not be in the past.");
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    public void Validate_WhenEmailInvalid_ShouldHaveValidationError(string invalidEmail)
    {
        var request = new CreateDriverRequest("Ahmed Hassan", "DL-123", FutureExpiry, null, invalidEmail);

        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("123")]
    public void Validate_WhenPhoneInvalid_ShouldHaveValidationError(string invalidPhone)
    {
        var request = new CreateDriverRequest("Ahmed Hassan", "DL-123", FutureExpiry, invalidPhone, null);

        var result = _validator.TestValidate(request);
        result.ShouldHaveValidationErrorFor(x => x.Phone);
    }
}
