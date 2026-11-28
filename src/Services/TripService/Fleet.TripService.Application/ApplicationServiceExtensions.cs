using Fleet.TripService.Application.Services;
using Fleet.TripService.Application.Validators;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Fleet.TripService.Application;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddTripApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateTripRequestValidator>();
        services.AddScoped<ITripAppService, TripAppService>();
        return services;
    }
}
