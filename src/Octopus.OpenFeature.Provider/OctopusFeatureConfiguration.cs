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
    /// An optional handler that the provider sends all its requests to the Feature Flags service through,
    /// for example one configured with a proxy, a trusted enterprise root CA, a connection lifetime,
    /// or delegating handlers for tracing and logging.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The provider builds its own <see cref="HttpClient" /> around the handler, and still sets the server address,
    /// <see cref="RequestTimeout" />, the <see cref="ClientIdentifier" /> as a Bearer token, and its client headers
    /// on that client. Those headers are not added to other requests made through the same handler.
    /// </para>
    /// <para>
    /// The caller owns the handler. The provider never disposes it, so it can be shared with other code or
    /// other providers. The handler, and any proxy it routes through, can see the Bearer client identifier.
    /// </para>
    /// <para>
    /// Read once, when the provider is constructed. Changing it afterwards has no effect.
    /// When not set, the provider uses its own default handler.
    /// </para>
    /// </remarks>
    public HttpMessageHandler? HttpMessageHandler { get; set; }

    public ILoggerFactory LoggerFactory { get; set; } = NullLoggerFactory.Instance;
}
