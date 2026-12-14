using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Octopus.OpenFeature.Provider.Tests;

public class FeatureFlagApiClientTests
{
    [Fact]
    public void AddOctopusClientHeader_SetsXOctopusClientHeader()
    {
        var config = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct"));
        using var httpClient = new HttpClient();

        FeatureFlagApiClient.AddOctopusClientHeader(httpClient, config);

        httpClient.DefaultRequestHeaders.Should().ContainKey("X-Octopus-Client");
    }

    [Fact]
    public void AddOctopusClientHeader_WithNameOnly_HeaderContainsProductNameAndProviderInformation()
    {
        var config = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct"));
        using var httpClient = new HttpClient();
        var expectedVersion = typeof(FeatureFlagApiClient).Assembly.GetName().Version?.ToString(3);

        FeatureFlagApiClient.AddOctopusClientHeader(httpClient, config);

        var headerValue = httpClient.DefaultRequestHeaders.GetValues("X-Octopus-Client").Single();
        headerValue.Should().Be($"MyProduct openfeature-provider-dotnet/{expectedVersion}");
    }

    [Fact]
    public void AddOctopusClientHeader_WithNameAndVersion_HeaderContainsProductAndProviderInformation()
    {
        var config = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct", "2024.1.0"));
        using var httpClient = new HttpClient();
        var expectedVersion = typeof(FeatureFlagApiClient).Assembly.GetName().Version?.ToString(3);

        FeatureFlagApiClient.AddOctopusClientHeader(httpClient, config);

        var headerValue = httpClient.DefaultRequestHeaders.GetValues("X-Octopus-Client").Single();
        headerValue.Should().Be($"MyProduct/2024.1.0 openfeature-provider-dotnet/{expectedVersion}");
    }

    [Fact]
    public void AddOctopusClientHeader_WithNameContainingUnsupportedChars_StripsCharsFromHeader()
    {
        // Note: More character checking tests are in ProductMetadataTests.cs

        var config = new OctopusFeatureConfiguration("test-id", new ProductMetadata("My Product"));
        using var httpClient = new HttpClient();
        var expectedVersion = typeof(FeatureFlagApiClient).Assembly.GetName().Version?.ToString(3);

        FeatureFlagApiClient.AddOctopusClientHeader(httpClient, config);

        var headerValue = httpClient.DefaultRequestHeaders.GetValues("X-Octopus-Client").Single();
        headerValue.Should().Be($"MyProduct openfeature-provider-dotnet/{expectedVersion}");
    }

    const string CheckPath = "/api/feature-flags/check/v4/";
    const string EvaluationsPath = "/api/feature-flags/evaluations/v4/";

    static FeatureFlagApiClient ClientFor(WireMockServer server)
    {
        var configuration = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct"))
        {
            ServerUri = new Uri(server.Url!)
        };

        return new FeatureFlagApiClient(configuration, NullLogger.Instance);
    }

    static IEnumerable<string> RequestedPaths(WireMockServer server)
        => server.LogEntries.Select(entry => entry.RequestMessage!.Path);

    [Fact]
    public async Task HaveFeaturesChanged_RequestsTheV4CheckEndpoint()
    {
        using var server = WireMockServer.Start();
        server
            .Given(Request.Create().WithPath(CheckPath).UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"contentHash":"{{Convert.ToBase64String([0x01, 0x02])}}"}"""));

        var haveFeaturesChanged = await ClientFor(server).HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);

        using var scope = new AssertionScope();
        RequestedPaths(server).Should().Equal(CheckPath);
        haveFeaturesChanged.Should().BeTrue();
    }

    [Fact]
    public async Task HaveFeaturesChanged_WhenTheContentHashIsUnchanged_ReportsNoChange()
    {
        using var server = WireMockServer.Start();
        server
            .Given(Request.Create().WithPath(CheckPath).UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"contentHash":"{{Convert.ToBase64String([0x01, 0x02])}}"}"""));

        var haveFeaturesChanged = await ClientFor(server).HaveFeaturesChanged([0x01, 0x02], CancellationToken.None);

        haveFeaturesChanged.Should().BeFalse();
    }

    [Fact]
    public async Task GetServerSideEvaluations_RequestsTheV4EvaluationsEndpoint()
    {
        using var server = WireMockServer.Start();
        server
            .Given(Request.Create().WithPath(EvaluationsPath).UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithHeader("ContentHash", Convert.ToBase64String([0x01, 0x02]))
                .WithBody("""[{"slug":"test-feature","value":true,"reason":"The flag is enabled for this environment."}]"""));

        var evaluationResponse = await ClientFor(server).GetServerSideEvaluations(CancellationToken.None);

        using var scope = new AssertionScope();
        RequestedPaths(server).Should().Equal(EvaluationsPath);
        evaluationResponse.Should().NotBeNull();
        evaluationResponse!.ContentHash.Should().Equal([0x01, 0x02]);
        evaluationResponse.Evaluations.Select(evaluation => evaluation.Slug).Should().Equal("test-feature");
    }

    static FeatureFlagApiClient ClientFor(WireMockServer server, Action<OctopusFeatureConfiguration> configure)
    {
        var configuration = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct"))
        {
            ServerUri = new Uri(server.Url!)
        };
        configure(configuration);

        return new FeatureFlagApiClient(configuration, NullLogger.Instance);
    }

    static WireMockServer ServerRespondingToCheck()
    {
        var server = WireMockServer.Start();
        server
            .Given(Request.Create().WithPath(CheckPath).UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody($$"""{"contentHash":"{{Convert.ToBase64String([0x01, 0x02])}}"}"""));

        return server;
    }

    static IEnumerable<string> HeaderValues(WireMockServer server, string name)
        => server.LogEntries.Select(entry => entry.RequestMessage!.Headers![name].Single());

    [Fact]
    public async Task TheClientIdentifierIsSentAsABearerToken()
    {
        using var server = ServerRespondingToCheck();

        await ClientFor(server).HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);

        HeaderValues(server, "Authorization").Should().Equal("Bearer test-id");
    }

    [Fact]
    public async Task TheReleaseVersionOverrideIsSentWhenConfigured()
    {
        using var server = ServerRespondingToCheck();

        var client = ClientFor(server, configuration => configuration.ReleaseVersionOverride = "2026.1.0");
        await client.HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);

        HeaderValues(server, OctopusHttpHeaderNames.ReleaseVersion).Should().Equal("2026.1.0");
    }

    [Fact]
    public async Task EveryRequestCarriesTheConfiguredHeaders()
    {
        using var server = ServerRespondingToCheck();
        var client = ClientFor(server);

        await client.HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);
        await client.HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);

        using var scope = new AssertionScope();
        HeaderValues(server, "Authorization").Should().Equal("Bearer test-id", "Bearer test-id");
        HeaderValues(server, "X-Octopus-Client").Should().HaveCount(2);
    }

    [Fact]
    public async Task RequestsUseOneLongLivedHttpClient()
    {
        // Disposing the api client disposes the underlying HttpClient, so a later request fails.
        // A client constructed per request would carry on working.
        using var server = ServerRespondingToCheck();
        var client = ClientFor(server);

        await client.HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);
        client.Dispose();

        var refresh = () => client.HaveFeaturesChanged([0x03, 0x04], CancellationToken.None);

        await refresh.Should().ThrowAsync<ObjectDisposedException>();
    }

    /// <summary>
    /// Never answers, standing in for a stalled proxy or a retry policy that keeps trying.
    /// </summary>
    class StallingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("Unreachable");
        }
    }

    static FeatureFlagApiClient ClientWith(HttpMessageHandler handler, Action<OctopusFeatureConfiguration>? configure = null)
    {
        var configuration = new OctopusFeatureConfiguration("test-id", new ProductMetadata("MyProduct"))
        {
            ServerUri = new Uri("https://features.example.com/"),
            HttpMessageHandler = handler
        };
        configure?.Invoke(configuration);

        return new FeatureFlagApiClient(configuration, NullLogger.Instance);
    }

    [Fact]
    public async Task WithAHandler_RequestsGoThroughIt_ToTheServerAddress_WithTheConfiguredHeaders()
    {
        var handler = new RecordingHttpMessageHandler();
        using var client = ClientWith(handler, configuration => configuration.ReleaseVersionOverride = "2026.1.0");

        var evaluationResponse = await client.GetServerSideEvaluations(TestContext.Current.CancellationToken);

        var request = handler.Requests.Should().ContainSingle().Subject;
        using var scope = new AssertionScope();
        request.RequestUri.Should().Be(new Uri("https://features.example.com" + RecordingHttpMessageHandler.EvaluationsPath));
        request.Headers.Authorization!.ToString().Should().Be("Bearer test-id");
        request.Headers.GetValues("X-Octopus-Client").Should().ContainSingle().Which.Should().StartWith("MyProduct openfeature-provider-dotnet/");
        request.Headers.GetValues(OctopusHttpHeaderNames.ReleaseVersion).Should().Equal("2026.1.0");
        evaluationResponse!.Evaluations.Select(evaluation => evaluation.Slug).Should().Equal(RecordingHttpMessageHandler.FlagSlug);
    }

    [Fact]
    public async Task WithAHandler_DisposingTheClient_LeavesTheHandlerUsable()
    {
        var handler = new RecordingHttpMessageHandler();
        var client = ClientWith(handler);

        await client.GetServerSideEvaluations(TestContext.Current.CancellationToken);
        client.Dispose();

        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        var send = () => invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "https://features.example.com" + RecordingHttpMessageHandler.CheckPath),
            TestContext.Current.CancellationToken);

        using var scope = new AssertionScope();
        handler.IsDisposed.Should().BeFalse();
        (await send.Should().NotThrowAsync()).Subject.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task WithAStalledHandler_RequestTimeoutStillEndsTheRequest()
    {
        using var client = ClientWith(new StallingHandler(), configuration => configuration.RequestTimeout = TimeSpan.FromMilliseconds(200));

        // The handler never answers, so only RequestTimeout can end the request. The outer limit makes the
        // test fail with a TimeoutException instead of hanging if it doesn't.
        var request = () => client.GetServerSideEvaluations(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        await request.Should().ThrowAsync<OperationCanceledException>();
    }
}
