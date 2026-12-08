using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StayDesk.Infrastructure.Persistence;

/// <summary>
/// Lets `dotnet ef migrations add` build the model without starting the API.
/// The connection string is never opened when generating migrations.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<StayDeskDbContext>
{
    public StayDeskDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<StayDeskDbContext>()
            .UseMySQL("server=localhost;port=3307;database=staydesk;user=staydesk;password=staydesk")
            .Options;
        return new StayDeskDbContext(options);
    }
}
