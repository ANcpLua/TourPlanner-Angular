using System.Net;
using System.Net.Http.Json;

namespace Tests.Fixtures;

public static class HttpTestHelper
{
    public static void SetupSuccess(Mock<HttpMessageHandler> mockHandler, object responseBody)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = responseBody is string s
                ? new StringContent(s, Encoding.UTF8, "application/json")
                : JsonContent.Create(responseBody, responseBody.GetType())
        };

        mockHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);
    }

    public static void SetupError(Mock<HttpMessageHandler> mockHandler, HttpStatusCode statusCode, string content)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(content, Encoding.UTF8, "text/plain")
        };

        mockHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);
    }

    public static void SetupFailure(Mock<HttpMessageHandler> mockHandler, Exception exception)
    {
        mockHandler
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(exception);
    }

    public static void VerifyPostRequest(Mock<HttpMessageHandler> mockHandler, string expectedEndpoint)
    {
        mockHandler
            .Protected()
            .Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    req.Method == HttpMethod.Post &&
                    req.RequestUri!.ToString().Contains(expectedEndpoint)),
                ItExpr.IsAny<CancellationToken>());
    }

    public static void VerifyNoRequest(Mock<HttpMessageHandler> mockHandler)
    {
        mockHandler
            .Protected()
            .Verify(
                "SendAsync",
                Times.Never(),
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>());
    }

    public static void VerifyRequestHeaders(Mock<HttpMessageHandler> mockHandler, string expectedApiKey)
    {
        mockHandler
            .Protected()
            .Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    HasBareAuthorization(req, expectedApiKey) &&
                    req.Headers.Accept.Any(static h => h.MediaType == "application/json")),
                ItExpr.IsAny<CancellationToken>());
    }

    // openrouteservice takes the key itself as the Authorization value, without a scheme.
    private static bool HasBareAuthorization(HttpRequestMessage request, string expectedApiKey)
    {
        return request.Headers.TryGetValues("Authorization", out var values) &&
               values.SequenceEqual([expectedApiKey]);
    }
}
