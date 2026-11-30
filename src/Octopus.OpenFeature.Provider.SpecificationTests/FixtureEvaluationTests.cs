using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Model;

namespace Octopus.OpenFeature.Provider.SpecificationTests;

public class FixtureEvaluationTests(Server server) : IClassFixture<Server>
{
    [Theory]
    [MemberData(nameof(Cases.All), MemberType = typeof(Cases))]
    public async Task Evaluate(string fixtureFileName, int caseIndex)
    {
        var fixture = Cases.LoadFixture(fixtureFileName);
        var testCase = fixture.Cases[caseIndex];
        var clientIdentifier = server.Configure(fixture.Response.GetRawText());
        var configuration = new OctopusFeatureConfiguration(clientIdentifier, new ProductMetadata("test-agent"))
        {
            ServerUri = new Uri(server.Url)
        };

        await Api.Instance.SetProviderAsync(new OctopusFeatureProvider(configuration), TestContext.Current.CancellationToken);
        Api.Instance.SetContext(BuildContext(testCase.Configuration.Context));
        var client = Api.Instance.GetClient();

        // Act
        var result = await client.GetBooleanDetailsAsync(testCase.Configuration.Slug, testCase.Configuration.DefaultValue, cancellationToken: TestContext.Current.CancellationToken);
        await Api.Instance.ShutdownAsync();

        // Assert
        Assert.Multiple(
            () => Assert.Equal(testCase.Expected.Value, result.Value),
            () => Assert.Equal(MapErrorCode(testCase.Expected.ErrorCode), result.ErrorType),
            () =>
            {
                // Fixtures only state a reason where the specification pins one down, so an absent reason is
                // not an assertion that the provider returned none.
                if (testCase.Expected.Reason is { } expectedReason)
                {
                    Assert.Equal(expectedReason, result.Reason);
                }
            }
        );
    }

    static EvaluationContext BuildContext(Dictionary<string, string?>? context)
    {
        var builder = EvaluationContext.Builder();

        context ??= [];
        foreach (var (key, value) in context)
        {
            // A null attribute is present in the context but holds no string, which is what a fixture
            // means by a null value — not an attribute the caller left out.
            builder.Set(key, value is null ? new Value() : new Value(value));
        }

        return builder.Build();
    }

    static ErrorType MapErrorCode(string? errorCode) => errorCode switch
    {
        "PROVIDER_NOT_READY" => ErrorType.ProviderNotReady,
        "FLAG_NOT_FOUND" => ErrorType.FlagNotFound,
        "PARSE_ERROR" => ErrorType.ParseError,
        "TYPE_MISMATCH" => ErrorType.TypeMismatch,
        "TARGETING_KEY_MISSING" => ErrorType.TargetingKeyMissing,
        "INVALID_CONTEXT" => ErrorType.InvalidContext,
        "PROVIDER_FATAL" => ErrorType.ProviderFatal,
        "GENERAL" => ErrorType.General,
        null => ErrorType.None,
        _ => throw new ArgumentException($"Unknown error code: {errorCode}")
    };
}
