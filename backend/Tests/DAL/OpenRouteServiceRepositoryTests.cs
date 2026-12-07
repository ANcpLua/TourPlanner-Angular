using System.Net;
using Contracts.Routes;
using DAL.Adapter;

namespace Tests.DAL;

[TestFixture]
public class OpenRouteServiceRepositoryTests
{
    [SetUp]
    public void Setup()
    {
        _mockHandler = new Mock<HttpMessageHandler>();
        _mockConfig = new Mock<IConfiguration>();
        _mockConfig.Setup(static c => c["AppSettings:OpenRouteServiceApiKey"]).Returns("test-api-key");
        _mockConfig.Setup(static c => c["AppSettings:OpenRouteServiceApiBaseUrl"]).Returns("https://api.heigit.org/openrouteservice");

        var httpClient = new HttpClient(_mockHandler.Object);
        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(static f => f.CreateClient("OpenRouteService")).Returns(httpClient);
        _sut = new OpenRouteServiceRepository(mockFactory.Object, _mockConfig.Object);
    }

    private Mock<HttpMessageHandler> _mockHandler = null!;
    private Mock<IConfiguration> _mockConfig = null!;
    private OpenRouteServiceRepository _sut = null!;

    private static readonly double[] ExpectedFirstPoint = [16.3738, 48.2082];
    private static readonly double[] ExpectedLastPoint = [13.4050, 52.5200];

    private const string ValidRouteResponse = """
        {
            "features": [{
                "geometry": {
                    "type": "LineString",
                    "coordinates": [
                        [16.3738, 48.2082],
                        [14.9456, 50.1234],
                        [13.4050, 52.5200]
                    ]
                },
                "properties": {
                    "summary": {
                        "distance": 523400.0,
                        "duration": 18000.0
                    }
                }
            }]
        }
        """;

    [TestCase("Car", "driving-car")]
    [TestCase("Bike", "cycling-regular")]
    [TestCase("Foot", "foot-walking")]
    public async Task ResolveRouteAsync_TransportTypes_MapsToCorrectGeoJsonEndpoint(string transportType, string expectedEndpoint)
    {
        HttpTestHelper.SetupSuccess(_mockHandler, ValidRouteResponse);

        await _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), transportType);

        HttpTestHelper.VerifyPostRequest(_mockHandler, $"v2/directions/{expectedEndpoint}/geojson");
    }

    [Test]
    public async Task ResolveRouteAsync_ValidResponse_ReturnsDistanceDurationAndGeometry()
    {
        HttpTestHelper.SetupSuccess(_mockHandler, ValidRouteResponse);

        var route = await _sut.ResolveRouteAsync(
            TestConstants.TestCoordinates, (52.52, 13.405), "Car");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(route.Distance, Is.EqualTo(523400.0));
            Assert.That(route.Duration, Is.EqualTo(18000.0));
            Assert.That(route.Geometry, Has.Length.EqualTo(3));
            Assert.That(route.Geometry[0], Is.EqualTo(ExpectedFirstPoint));
            Assert.That(route.Geometry[2], Is.EqualTo(ExpectedLastPoint));
        }
    }

    [Test]
    public async Task ResolveRouteAsync_SetsAuthorizationAndAcceptHeaders()
    {
        HttpTestHelper.SetupSuccess(_mockHandler, ValidRouteResponse);

        await _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car");

        HttpTestHelper.VerifyRequestHeaders(_mockHandler, "test-api-key");
    }

    [Test]
    public async Task ResolveRouteAsync_PostsToCorrectEndpoint()
    {
        HttpTestHelper.SetupSuccess(_mockHandler, ValidRouteResponse);

        await _sut.ResolveRouteAsync((48.2082, 16.3738), (52.52, 13.405), "Car");

        HttpTestHelper.VerifyPostRequest(_mockHandler, "https://api.heigit.org/openrouteservice/v2/directions/driving-car/geojson");
    }

    [Test]
    public void ResolveRouteAsync_UnsupportedTransportType_ThrowsArgumentOutOfRangeException()
    {
        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Segway"),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void ResolveRouteAsync_ServerErrorWithoutJson_ThrowsRoutingUnavailableWithStatus()
    {
        HttpTestHelper.SetupError(_mockHandler, HttpStatusCode.InternalServerError, "Server Error");

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingUnavailableException>()
                .With.Message.EqualTo("openrouteservice answered HTTP 500."));
    }

    [Test]
    public void ResolveRouteAsync_RejectedKey_ThrowsRoutingUnavailableWithProviderMessage()
    {
        HttpTestHelper.SetupError(_mockHandler, HttpStatusCode.Forbidden,
            """{"error": "Access to this API has been disallowed"}""");

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingUnavailableException>()
                .With.Message.EqualTo("openrouteservice answered HTTP 403: Access to this API has been disallowed"));
    }

    [Test]
    public void ResolveRouteAsync_ProviderUnreachable_ThrowsRoutingUnavailableWithCause()
    {
        var failure = new HttpRequestException("Name or service not known");
        HttpTestHelper.SetupFailure(_mockHandler, failure);

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingUnavailableException>().With.InnerException.SameAs(failure));
    }

    [Test]
    public void ResolveRouteAsync_ResponseWithoutRoute_ThrowsRoutingUnavailable()
    {
        HttpTestHelper.SetupSuccess(_mockHandler, "{}");

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingUnavailableException>().With.InnerException.TypeOf<KeyNotFoundException>());
    }

    [Test]
    public void ResolveRouteAsync_CallerCancels_ThrowsOperationCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        HttpTestHelper.SetupFailure(_mockHandler, new TaskCanceledException());

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car", cancellation.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("CHANGE_ME")]
    public void ResolveRouteAsync_ApiKeyMissingOrPlaceholder_ThrowsRoutingNotConfigured(string? apiKey)
    {
        _mockConfig.Setup(static c => c["AppSettings:OpenRouteServiceApiKey"]).Returns(apiKey);

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingNotConfiguredException>()
                .With.Message.Contains("AppSettings__OpenRouteServiceApiKey"));
        HttpTestHelper.VerifyNoRequest(_mockHandler);
    }

    [Test]
    public void ResolveRouteAsync_MissingBaseUrl_ThrowsRoutingNotConfigured()
    {
        _mockConfig.Setup(static c => c["AppSettings:OpenRouteServiceApiBaseUrl"]).Returns((string?)null);

        Assert.That(
            () => _sut.ResolveRouteAsync(TestConstants.TestCoordinates, (52.52, 13.405), "Car"),
            Throws.TypeOf<RoutingNotConfiguredException>()
                .With.Message.Contains("AppSettings:OpenRouteServiceApiBaseUrl"));
    }

    [TestCase("<html>410: GONE</html>", null)]
    [TestCase("[]", null)]
    [TestCase("""{"info": {}}""", null)]
    [TestCase("""{"error": "Access to this API has been disallowed"}""", "Access to this API has been disallowed")]
    [TestCase("""{"error": {"code": 2010, "message": "Could not find routable point"}}""", "Could not find routable point")]
    [TestCase("""{"error": {"code": 2010}}""", null)]
    [TestCase("""{"error": 2010}""", null)]
    public void ReadErrorMessage_ProviderBodies_ExtractsMessage(string body, string? expected)
    {
        Assert.That(OpenRouteServiceRepository.ReadErrorMessage(body), Is.EqualTo(expected));
    }
}
