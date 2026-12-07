using BL.Interfaces;
using Contracts.Routes;
using Microsoft.AspNetCore.Http.HttpResults;

namespace API.Endpoints;

public static partial class RouteEndpoints
{
    internal const string NotConfiguredDetail =
        "Routing is not configured: set AppSettings__OpenRouteServiceApiKey to an openrouteservice API key " +
        "(free with a HeiGIT account, https://account.heigit.org). The API log names the missing setting.";

    internal const string FailedDetail =
        "openrouteservice did not return a route. The API log has the reason.";

    public static IEndpointRouteBuilder MapRouteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var routes = endpoints.MapGroup(ApiRoute.Routes.Path).WithTags(ApiTag.Routes);
        routes.MapPost(ApiRoute.Routes.Resolve, ResolveRoute)
            .ProducesValidationProblem();
        return endpoints;
    }

    internal static async Task<Results<Ok<ResolveRouteResponse>, ProblemHttpResult>> ResolveRoute(
        ResolveRouteRequest request,
        IRouteService routeService,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        try
        {
            var route = await routeService.ResolveRouteAsync(
                (request.FromLatitude, request.FromLongitude),
                (request.ToLatitude, request.ToLongitude),
                request.TransportType,
                cancellationToken
            );

            return TypedResults.Ok(new ResolveRouteResponse
            {
                Distance = route.Distance,
                Duration = route.Duration,
                Geometry = route.Geometry
            });
        }
        catch (RoutingNotConfiguredException exception)
        {
            LogRoutingFailed(loggerFactory.CreateLogger(typeof(RouteEndpoints)), exception);
            return TypedResults.Problem(
                NotConfiguredDetail,
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Routing is not configured");
        }
        catch (RoutingUnavailableException exception)
        {
            LogRoutingFailed(loggerFactory.CreateLogger(typeof(RouteEndpoints)), exception);
            return TypedResults.Problem(
                FailedDetail,
                statusCode: StatusCodes.Status502BadGateway,
                title: "Routing failed");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Route resolution failed")]
    private static partial void LogRoutingFailed(ILogger logger, Exception exception);
}
