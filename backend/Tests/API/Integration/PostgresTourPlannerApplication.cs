using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tests.API.Integration;

/// <summary>
/// The API as it runs in production: Autofac's Npgsql context, the startup migration and the
/// real PostgreSQL health check, pointed at the given database.
/// </summary>
internal sealed class PostgresTourPlannerApplication(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("ConnectionStrings:TourPlannerDatabase", connectionString);
    }
}
