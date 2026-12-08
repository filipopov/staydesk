using Microsoft.EntityFrameworkCore;
using StayDesk.Infrastructure.Persistence;

namespace StayDesk.Api.Startup;

public static class DatabaseInitializer
{
    /// <summary>
    /// Applies EF Core migrations and seeds demo data when configured (local and docker-compose runs).
    /// In a real deployment migrations run as a pipeline step, so both flags default to off.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        var migrate = app.Configuration.GetValue("Database:Migrate", false);
        var seed = app.Configuration.GetValue("Database:Seed", false);
        if (!migrate && !seed)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StayDeskDbContext>();

        if (migrate)
        {
            await db.Database.MigrateAsync();
        }

        if (seed)
        {
            await DemoData.SeedAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>());
        }
    }
}
