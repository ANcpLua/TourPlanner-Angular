using Autofac;
using DAL.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Tests.API.Integration;

internal sealed class TourPlannerApplication : WebApplicationFactory<Program>
{
    private readonly DbContextOptions<TourPlannerContext> _inMemoryOptions =
        new DbContextOptionsBuilder<TourPlannerContext>()
            .UseInMemoryDatabase($"TourPlannerTest_{Guid.NewGuid():N}")
            .Options;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.ConfigureTestServices(static services =>
        {
            services.Configure<HealthCheckServiceOptions>(static options =>
            {
                options.Registrations.Clear();
                options.Registrations.Add(new HealthCheckRegistration(
                    "test-health",
                    static _ => new HealthyHealthCheck(),
                    null,
                    null));
            });
        });
    }

    // PostgreContextModule registers TourPlannerContext in Autofac, after the IServiceCollection
    // registrations, so a ConfigureTestServices override never wins; replace it in the container.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureContainer<ContainerBuilder>(container =>
            container.Register(_ => new TourPlannerContext(_inMemoryOptions)).InstancePerLifetimeScope());
        return base.CreateHost(builder);
    }

    private sealed class HealthyHealthCheck : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(HealthCheckResult.Healthy());
        }
    }
}
