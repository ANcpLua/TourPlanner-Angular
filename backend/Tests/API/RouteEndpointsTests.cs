using API.Endpoints;
using BL.Interfaces;
using Contracts.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace Tests.API;

[TestFixture]
public class RouteEndpointsTests
{
    [SetUp]
    public void Setup()
    {
        _mockRouteService = new Mock<IRouteService>();
        _logger = new Mock<ILogger>();
        _logger.Setup(static l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _loggerFactory = new Mock<ILoggerFactory>();
        _loggerFactory.Setup(static f => f.CreateLogger(It.IsAny<string>())).Returns(_logger.Object);
    }

    private Mock<IRouteService> _mockRouteService = null!;
    private Mock<ILogger> _logger = null!;
    private Mock<ILoggerFactory> _loggerFactory = null!;

    [Test]
    public async Task ResolveRoute_ValidRequest_ReturnsDistanceDurationAndGeometry()
    {
        var geometry = new double[][] { [16.3738, 48.2082], [13.405, 52.52] };
        _mockRouteService
            .Setup(static s => s.ResolveRouteAsync(
                It.IsAny<(double, double)>(),
                It.IsAny<(double, double)>(),
                "Car",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolvedRoute(523400.0, 18000.0, geometry));

        var request = new ResolveRouteRequest
        {
            FromLatitude = 48.2082,
            FromLongitude = 16.3738,
            ToLatitude = 52.52,
            ToLongitude = 13.405,
            TransportType = "Car"
        };

        var result = await RouteEndpoints.ResolveRoute(
            request, _mockRouteService.Object, NullLoggerFactory.Instance, CancellationToken.None);

        Assert.That(result.Result, Is.TypeOf<Ok<ResolveRouteResponse>>());
        var ok = (Ok<ResolveRouteResponse>)result.Result;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ok.Value?.Distance, Is.EqualTo(523400.0));
            Assert.That(ok.Value?.Duration, Is.EqualTo(18000.0));
            Assert.That(ok.Value?.Geometry, Is.EqualTo(geometry));
        }
    }

    [Test]
    public async Task ResolveRoute_RoutingNotConfigured_Returns503WithReason()
    {
        SetupFailure(new RoutingNotConfiguredException("Routing is not configured: set the key."));

        var result = await RouteEndpoints.ResolveRoute(ValidRequest(), _mockRouteService.Object, _loggerFactory.Object, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status503ServiceUnavailable, RouteEndpoints.NotConfiguredDetail);
        VerifyWarningLogged();
    }

    [Test]
    public async Task ResolveRoute_ProviderFails_Returns502WithReason()
    {
        SetupFailure(new RoutingUnavailableException("openrouteservice answered HTTP 403: Access to this API has been disallowed"));

        var result = await RouteEndpoints.ResolveRoute(ValidRequest(), _mockRouteService.Object, _loggerFactory.Object, CancellationToken.None);

        AssertProblem(result, StatusCodes.Status502BadGateway, RouteEndpoints.FailedDetail);
        VerifyWarningLogged();
    }

    private void VerifyWarningLogged()
    {
        _logger.Verify(
            static l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once());
    }

    private void SetupFailure(Exception exception)
    {
        _mockRouteService
            .Setup(static s => s.ResolveRouteAsync(
                It.IsAny<(double, double)>(),
                It.IsAny<(double, double)>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
    }

    private static ResolveRouteRequest ValidRequest()
    {
        return new ResolveRouteRequest
        {
            FromLatitude = 48.2082,
            FromLongitude = 16.3738,
            ToLatitude = 52.52,
            ToLongitude = 13.405,
            TransportType = "Car"
        };
    }

    private static void AssertProblem(
        Results<Ok<ResolveRouteResponse>, ProblemHttpResult> result, int expectedStatus, string expectedDetail)
    {
        Assert.That(result.Result, Is.TypeOf<ProblemHttpResult>());
        var problem = (ProblemHttpResult)result.Result;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(problem.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(problem.ProblemDetails.Detail, Is.EqualTo(expectedDetail));
        }
    }

    [Test]
    public void MapRouteEndpoints_RegistersEndpoints()
    {
        var builder = WebApplication.CreateBuilder();
        var app = builder.Build();
        var result = app.MapRouteEndpoints();

        Assert.That(result, Is.Not.Null);
        IEndpointRouteBuilder dataSource = app;
        Assert.That(dataSource.DataSources, Is.Not.Empty);
    }

}
