using System.Net;
using API.Endpoints;
using DAL.Infrastructure;
using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Tests.API.Integration;

/// <summary>
/// Starts the API against an empty PostgreSQL in Docker (Testcontainers), the way a fresh clone
/// runs it. Without Docker the fixture is skipped, so <c>dotnet test</c> still passes on such a
/// machine; when the CI variable is set (GitHub Actions sets CI=true) a missing Docker fails it
/// instead, so CI cannot drop these tests or their coverage unnoticed.
/// </summary>
[TestFixture]
public class PostgresIntegrationTests
{
    // Same PostgreSQL release as deploy/compose.yaml.
    private const string PostgresImage = "postgres:18.4";

    private PostgreSqlContainer? _postgres;
    private PostgresTourPlannerApplication? _app;

    private PostgresTourPlannerApplication App =>
        _app ?? throw new InvalidOperationException("PostgreSQL was not started.");

    [OneTimeSetUp]
    public async Task StartPostgreSqlAsync()
    {
        try
        {
            _postgres = new PostgreSqlBuilder(PostgresImage).Build();
            await _postgres.StartAsync();
        }
        catch (DockerUnavailableException exception) when (Environment.GetEnvironmentVariable("CI") is null)
        {
            Assert.Ignore($"Docker is not available, so the PostgreSQL tests are skipped: {exception.Message}");
        }

        _app = new PostgresTourPlannerApplication(_postgres.GetConnectionString());
    }

    [OneTimeTearDown]
    public async Task StopPostgreSqlAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync();
        if (_postgres is not null)
            await _postgres.DisposeAsync();
    }

    [Test]
    public async Task Startup_FreshDatabase_AppliesEveryMigration()
    {
        using var scope = App.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<TourPlannerContext>().Database;

        var applied = await database.GetAppliedMigrationsAsync();
        var pending = await database.GetPendingMigrationsAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(database.IsNpgsql(), Is.True);
            Assert.That(applied, Is.EquivalentTo(database.GetMigrations()));
            Assert.That(pending, Is.Empty);
        }
    }

    [Test]
    public async Task RegisterThenLogin_FreshDatabase_Succeeds()
    {
        await AuthFlow.RegisterThenLoginAsync(App);
    }

    [Test]
    public async Task Health_ReachableDatabase_ReturnsOk()
    {
        using var client = App.CreateClient();

        using var response = await client.GetAsync(ApiRoute.Health);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
