using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Contracts.Routes;
using DAL.Interfaces;
using Microsoft.Extensions.Configuration;

namespace DAL.Adapter;

public class OpenRouteServiceRepository(IHttpClientFactory httpClientFactory, IConfiguration configuration) : IRouteRepository
{
    internal const string ApiKeySetting = "AppSettings:OpenRouteServiceApiKey";
    internal const string BaseUrlSetting = "AppSettings:OpenRouteServiceApiBaseUrl";

    // The placeholder that appsettings.json and deploy/compose.yaml ship with.
    internal const string PlaceholderApiKey = "CHANGE_ME";

    public async Task<ResolvedRoute> ResolveRouteAsync(
        (double Latitude, double Longitude) from,
        (double Latitude, double Longitude) destination,
        string transportType,
        CancellationToken cancellationToken = default
    )
    {
        var endpoint = GetEndpointForTransportType(transportType);
        var apiKey = configuration[ApiKeySetting];
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey == PlaceholderApiKey)
            throw new RoutingNotConfiguredException(
                "Routing is not configured: set AppSettings__OpenRouteServiceApiKey to an openrouteservice API key " +
                "(free with a HeiGIT account, https://account.heigit.org).");

        var baseUrl = configuration[BaseUrlSetting];
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new RoutingNotConfiguredException($"Routing is not configured: {BaseUrlSetting} is missing.");

        using var client = httpClientFactory.CreateClient("OpenRouteService");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        // openrouteservice takes the bare key, as its own client GIScience/openrouteservice-py sends it.
        _ = client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", apiKey);

        using var content = new StringContent(
            JsonSerializer.Serialize(new
            {
                coordinates = (double[][])[[from.Longitude, from.Latitude], [destination.Longitude, destination.Latitude]]
            }),
            Encoding.UTF8,
            "application/json"
        );

        try
        {
            using var response = await client.PostAsync($"{baseUrl}/v2/directions/{endpoint}/geojson", content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new RoutingUnavailableException(ReadErrorMessage(body) is { } error
                    ? $"openrouteservice answered HTTP {(int)response.StatusCode}: {error}"
                    : $"openrouteservice answered HTTP {(int)response.StatusCode}.");

            return ParseRoute(body);
        }
        catch (Exception exception) when (exception is not RoutingUnavailableException && !cancellationToken.IsCancellationRequested)
        {
            throw new RoutingUnavailableException(
                $"openrouteservice could not be reached or sent no readable route: {exception.Message}", exception);
        }
    }

    internal static string? ReadErrorMessage(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("error", out var error))
                return null;

            return error.ValueKind switch
            {
                JsonValueKind.String => error.GetString(),
                JsonValueKind.Object when error.TryGetProperty("message", out var message) => message.ToString(),
                _ => null
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ResolvedRoute ParseRoute(string body)
    {
        using var json = JsonDocument.Parse(body);
        var feature = json.RootElement.GetProperty("features")[0];
        var summary = feature.GetProperty("properties").GetProperty("summary");
        var coordinates = feature.GetProperty("geometry").GetProperty("coordinates");

        var geometry = new double[coordinates.GetArrayLength()][];
        for (var i = 0; i < geometry.Length; i++)
        {
            var point = coordinates[i];
            geometry[i] = [point[0].GetDouble(), point[1].GetDouble()];
        }

        return new ResolvedRoute(
            summary.GetProperty("distance").GetDouble(),
            summary.GetProperty("duration").GetDouble(),
            geometry
        );
    }

    private static string GetEndpointForTransportType(string transportType)
    {
        return transportType switch
        {
            "Car" => "driving-car",
            "Bike" => "cycling-regular",
            "Foot" => "foot-walking",
            _ => throw new ArgumentOutOfRangeException(nameof(transportType), transportType, "Unsupported transport type")
        };
    }
}
