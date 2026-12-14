using System.Net;
using System.Text;
using FluentAssertions;
using FluentAssertions.Execution;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Model;

namespace Octopus.OpenFeature.Provider.Tests;

[Collection(OpenFeatureApiCollection.Name)]
public class CustomHttpMessageHandlerTests
{
    const string CheckPath = "/api/feature-flags/check/v4/";
    const string EvaluationsPath = "/api/feature-flags/evaluations/v4/";

    static readonly byte[] ContentHash = [0x01, 0x02];

    /// <summary>
    /// Stands in for the handler an application would configure with its proxy and certificate trust.
    /// Records every request and answers the check and evaluations endpoints with canned responses.
    /// </summary>
    class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public bool IsDisposed { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);

            var response = request.RequestUri!.AbsolutePath switch
            {
                EvaluationsPath => Evaluations(),
                CheckPath => Json($$"""{"contentHash":"{{Convert.ToBase64String(ContentHash)}}"}"""),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound)
            };

            return Task.FromResult(response);
        }

        static HttpResponseMessage Evaluations()
        {
            var response = Json("""[{"slug":"my-flag","value":true,"reason":"The flag is enabled for this environment."}]""");
            response.Headers.Add("ContentHash", Convert.ToBase64String(ContentHash));
            return response;
        }

        static HttpResponseMessage Json(string body)
            => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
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

    static OctopusFeatureConfiguration ConfigurationWith(HttpMessageHandler handler) =>
        new("test-id", new ProductMetadata("MyProduct"))
        {
            ServerUri = new Uri("https://features.example.com/"),
            HttpMessageHandler = handler
        };

    [Fact]
    public async Task Initialize_SendsRequestsThroughTheSuppliedHandler_AndEvaluatesFromItsResponse()
    {
        var handler = new RecordingHandler();
        var provider = new OctopusFeatureProvider(ConfigurationWith(handler));

        await provider.InitializeAsync(EvaluationContext.Empty, TestContext.Current.CancellationToken);
        var result = await provider.ResolveBooleanValueAsync("my-flag", false, cancellationToken: TestContext.Current.CancellationToken);
        await provider.ShutdownAsync(TestContext.Current.CancellationToken);

        using var scope = new AssertionScope();
        handler.Requests.Select(request => request.RequestUri!.AbsolutePath).Should().Equal(EvaluationsPath);
        result.Value.Should().BeTrue();
    }

    [Fact]
    public async Task RequestsThroughTheSuppliedHandler_GoToTheServerAddress_AndCarryTheOctopusHeaders()
    {
        var handler = new RecordingHandler();
        var configuration = ConfigurationWith(handler);
        configuration.ReleaseVersionOverride = "2026.1.0";
        var provider = new OctopusFeatureProvider(configuration);

        await provider.InitializeAsync(EvaluationContext.Empty, TestContext.Current.CancellationToken);
        await provider.ShutdownAsync(TestContext.Current.CancellationToken);

        var request = handler.Requests.Should().ContainSingle().Subject;
        using var scope = new AssertionScope();
        request.RequestUri.Should().Be(new Uri("https://features.example.com/api/feature-flags/evaluations/v4/"));
        request.Headers.Authorization!.ToString().Should().Be("Bearer test-id");
        request.Headers.GetValues("X-Octopus-Client").Should().ContainSingle().Which.Should().StartWith("MyProduct openfeature-provider-dotnet/");
        request.Headers.GetValues(OctopusHttpHeaderNames.ReleaseVersion).Should().Equal("2026.1.0");
    }

    [Fact]
    public async Task AfterShutdown_TheSuppliedHandlerIsNotDisposed_AndCanStillSendRequests()
    {
        var handler = new RecordingHandler();
        var provider = new OctopusFeatureProvider(ConfigurationWith(handler));

        await provider.InitializeAsync(EvaluationContext.Empty, TestContext.Current.CancellationToken);
        await provider.ShutdownAsync(TestContext.Current.CancellationToken);

        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        var send = () => invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "https://features.example.com" + CheckPath),
            TestContext.Current.CancellationToken);

        using var scope = new AssertionScope();
        handler.IsDisposed.Should().BeFalse();
        (await send.Should().NotThrowAsync()).Subject.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WhenTheSuppliedHandlerStalls_RequestTimeoutStillEndsTheRequest_AndEvaluationFallsBackToTheDefault()
    {
        var configuration = ConfigurationWith(new StallingHandler());
        configuration.RequestTimeout = TimeSpan.FromMilliseconds(200);
        var provider = new OctopusFeatureProvider(configuration);
        var domain = nameof(WhenTheSuppliedHandlerStalls_RequestTimeoutStillEndsTheRequest_AndEvaluationFallsBackToTheDefault);

        var initialize = Api.Instance.SetProviderAsync(domain, provider, TestContext.Current.CancellationToken);
        try
        {
            var finished = await Task.WhenAny(initialize, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            finished.Should().BeSameAs(initialize, "the request timeout should end the stalled request");
            await initialize;

            var result = await Api.Instance.GetClient(domain).GetBooleanDetailsAsync("my-flag", true, cancellationToken: TestContext.Current.CancellationToken);

            using var scope = new AssertionScope();
            result.Value.Should().BeTrue("evaluation should fall back to the default value");
            result.ErrorType.Should().Be(ErrorType.FlagNotFound);
        }
        finally
        {
            await Api.Instance.ShutdownAsync();
        }
    }
}
