namespace Contracts.Routes;

/// <summary>
/// The routing provider (openrouteservice) could not resolve a route: it was unreachable,
/// answered with an error or sent a response that is not a route.
/// </summary>
public class RoutingUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>
/// Routing cannot run because its API key or base URL is not configured.
/// </summary>
public sealed class RoutingNotConfiguredException(string message)
    : RoutingUnavailableException(message);
