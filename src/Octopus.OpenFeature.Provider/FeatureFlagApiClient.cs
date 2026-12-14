using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Octopus.OpenFeature.Provider.V4;

namespace Octopus.OpenFeature.Provider;

internal interface IFeatureFlagApiClient
{
    Task<bool> HaveFeaturesChanged(byte[] contentHash, CancellationToken cancellationToken);
    Task<EvaluationResponse?> GetServerSideEvaluations(CancellationToken cancellationToken);
}

/// <summary>
/// Responsible for determining if feature flags have been modified and for retrieving their server-side evaluations.
/// </summary>
internal class FeatureFlagApiClient : IFeatureFlagApiClient, IDisposable
{
    readonly OctopusFeatureConfiguration configuration;
    readonly ILogger logger;
    readonly HttpClient client;

    public FeatureFlagApiClient(OctopusFeatureConfiguration configuration, ILogger logger)
    {
        this.configuration = configuration;
        this.logger = logger;
        client = CreateHttpClient(configuration);
    }

    static HttpClient CreateHttpClient(OctopusFeatureConfiguration configuration)
    {
        // A supplied handler belongs to the caller, so the client must not dispose it.
        var client = configuration.HttpMessageHandler is { } handler
            ? new HttpClient(handler, disposeHandler: false)
            : new HttpClient();

        client.BaseAddress = configuration.ServerUri;
        client.Timeout = configuration.RequestTimeout;

        AddOctopusClientHeader(client, configuration);

        // A typed value skips the header parsing that Add performs on a raw string.
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", configuration.ClientIdentifier);

        if (configuration.ReleaseVersionOverride is not null)
        {
            client.DefaultRequestHeaders.Add(OctopusHttpHeaderNames.ReleaseVersion, configuration.ReleaseVersionOverride);
        }

        return client;
    }

    public async Task<bool> HaveFeaturesChanged(byte[] contentHash, CancellationToken cancellationToken)
    {
        if (contentHash.Length == 0)
        {
            return true;
        }

        FeatureCheck? hash = null;

        var result = await client.GetAsync("api/feature-flags/check/v4/", cancellationToken);

        if (result.IsSuccessStatusCode)
        {
            var rawResult = await result.Content.ReadAsStringAsync();

            hash = JsonSerializer.Deserialize(rawResult, ProviderJsonContext.Default.FeatureCheck);
        }

        if (hash is null)
        {
            throw new InvalidOperationException("Failed to retrieve feature flags for client identifier. Check did not return a valid content hash.");
        }

        var haveFeaturesChanged = !hash.ContentHash.SequenceEqual(contentHash);

        return haveFeaturesChanged;
    }

    internal static void AddOctopusClientHeader(HttpClient client, OctopusFeatureConfiguration configuration)
    {
        var clientHeaderValueBuilder = new StringBuilder(configuration.ProductMetadata.Name);

        if (configuration.ProductMetadata.Version is not null)
        {
            clientHeaderValueBuilder.Append($"/{configuration.ProductMetadata.Version}");
        }

        clientHeaderValueBuilder.Append(
            $" openfeature-provider-dotnet/{typeof(FeatureFlagApiClient).Assembly.GetName().Version?.ToString(3)}"
        );

        client.DefaultRequestHeaders.Add("X-Octopus-Client", clientHeaderValueBuilder.ToString());
    }

    internal sealed class FeatureCheck(byte[] contentHash)
    {
        public byte[] ContentHash { get; } = contentHash;
    }

    /// <summary>
    /// Retrieves the server-side evaluated feature flags for a given installation and project.
    /// This method will return null if:
    /// - Flags are not found for the installation and id
    /// - We don't receive a ContentHash header
    /// - We cannot deserialize the content response
    /// </summary>
    public async Task<EvaluationResponse?> GetServerSideEvaluations(CancellationToken cancellationToken)
    {
        var response = await client.GetAsync("api/feature-flags/evaluations/v4/", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            logger.LogWarning("Failed to retrieve feature flags for client identifier {ClientIdentifier} from {ServerUri}", configuration.ClientIdentifier, configuration.ServerUri);
            return null;
        }

        if (!response.Headers.TryGetValues("ContentHash", out var values))
        {
            logger.LogWarning("Feature flag response from {ServerUri} did not contain expected ContentHash header", configuration.ServerUri);
            return null;
        }

        var headerValues = values.ToArray();
        if (!headerValues.Any())
        {
            logger.LogWarning("Feature flag response from {ServerUri} returned an empty ContentHash header", configuration.ServerUri);
            return null;
        }

        var rawContentHash = headerValues.First();

        var result = await response.Content.ReadAsStringAsync();

        var evaluations = JsonSerializer.Deserialize(result, ProviderJsonContext.Default.ServerSideEvaluationArray);

        if (evaluations is null)
        {
            logger.LogWarning("Feature flag response content from {ServerUri} was empty", configuration.ServerUri);
            return null;
        }

        var evaluationResponse = new EvaluationResponse(evaluations, Convert.FromBase64String(rawContentHash));

        return evaluationResponse;
    }

    public void Dispose()
    {
        client.Dispose();
    }
}
