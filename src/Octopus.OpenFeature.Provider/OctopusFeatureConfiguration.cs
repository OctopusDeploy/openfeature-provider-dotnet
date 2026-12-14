using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Octopus.OpenFeature.Provider;

public class OctopusFeatureConfiguration
{
    const string DefaultServerUri = "https://features.octopus.com";

    public OctopusFeatureConfiguration(string clientIdentifier, ProductMetadata productMetadata)
    {
        ClientIdentifier = clientIdentifier;
        ProductMetadata = productMetadata;
        var serverUri = Environment.GetEnvironmentVariable("OctoToggle__Url");
        ServerUri = serverUri is not null ? new Uri(serverUri) : new Uri(DefaultServerUri);
    }

    public Uri ServerUri { get; internal set; }

    /// <summary>
    /// Overrides the application release version embedded in the ClientIdentifier
    /// </summary>
    public string? ReleaseVersionOverride { get; set; }

    /// <summary>
    /// The ClientIdentifier provided by the Octopus variable Octopus.FeatureFlags.ClientIdentifier
    /// </summary>
    public string ClientIdentifier { get; set; }

    /// <summary>
    /// Metadata about the product using the OpenFeature provider
    /// </summary>
    public ProductMetadata ProductMetadata { get; set; }

    /// <summary>
    /// The amount of time between checks to see if new feature flag evaluations are available
    /// The cache will be refreshed if new evaluations are available
    /// </summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long a request to the Feature Flags service may take before it is abandoned.
    /// Covers the whole request, the TCP connect included, and should be kept well under
    /// <see cref="CacheDuration" /> so a stalled request cannot hold up the next refresh.
    /// When <see cref="HttpMessageHandler" /> is set, the timeout also covers everything that handler does,
    /// retries included.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// An optional handler for the provider's requests, for example one configured with a proxy or an enterprise root CA.
    /// The provider never disposes it. Read once, when the provider is constructed.
    /// </summary>
    public HttpMessageHandler? HttpMessageHandler { get; set; }

    public ILoggerFactory LoggerFactory { get; set; } = NullLoggerFactory.Instance;
}
