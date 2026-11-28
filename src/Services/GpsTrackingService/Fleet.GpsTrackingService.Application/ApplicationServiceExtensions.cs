using FluentValidation;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.GpsTrackingService.Application.Validators;
using Microsoft.Extensions.DependencyInjection;

namespace Fleet.GpsTrackingService.Application;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddGpsTrackingApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<GpsPingMessageValidator>();

        services.AddScoped<IGpsPingProcessingService, GpsPingProcessingService>();
        services.AddScoped<IGpsQueryService, GpsQueryService>();
        services.AddScoped<IGeofenceService, GeofenceService>();

        return services;
    }
}
