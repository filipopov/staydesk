using Microsoft.Extensions.DependencyInjection;
using StayDesk.Application.Assistant;
using StayDesk.Application.Availability;
using StayDesk.Application.Dashboard;
using StayDesk.Application.Reservations;
using StayDesk.Application.Rooms;

namespace StayDesk.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use cases. Scoped = one instance per HTTP request, like the DbContext they use.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AvailabilityService>();
        services.AddScoped<ReservationService>();
        services.AddScoped<RoomService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<AssistantTools>();
        return services;
    }
}
