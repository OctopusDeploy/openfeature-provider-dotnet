using System.Text.Json;
using FluentAssertions;
using FluentAssertions.Execution;
using Octopus.OpenFeature.Provider.V4;
using OpenFeature.Constant;
using OpenFeature.Error;
using OpenFeature.Model;

namespace Octopus.OpenFeature.Provider.Tests.V4;

/// <summary>
/// A response the server could not legitimately have sent throws <see cref="ParseErrorException"/>. The
/// one exception — a condition type this client does not recognise — is covered by
/// <see cref="UnrecognisedConditionTests"/>.
///
/// Every case is deserialised rather than constructed: the declared types are non-nullable, so these
/// shapes are only reachable off the wire.
/// </summary>
public class MalformedEvaluationTests
{
    /// <summary>Satisfies every rule below, so a flag that failed to throw would visibly turn on.</summary>
    static EvaluationContext MatchingContext()
        => Contexts.OpenFeature(Contexts.TargetingKey, ("license", "trial"), ("ring", "beta"));

    static ServerSideEvaluation Flag(string json)
        => JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ServerSideEvaluation)!;

    [Theory]
    // Neither shape, or both at once.
    [InlineData("""{ "slug": "my-feature" }""",
        "The flag has neither a value nor rules.")]
    [InlineData("""{ "slug": "my-feature", "value": true, "reason": "Enabled.", "evaluationKey": "evaluation-key", "rules": [ { "name": "Beta ring", "conditions": [ { "type": "context-attribute-is-one-of", "key": "ring", "values": [ "beta" ] } ] } ] }""",
        "The flag has both a server-resolved value and client-side rules.")]
    // Deferred, but not evaluable.
    [InlineData("""{ "slug": "my-feature", "rules": [ { "name": "Beta ring", "conditions": [ { "type": "context-attribute-is-one-of", "key": "ring", "values": [ "beta" ] } ] } ] }""",
        "The flag defers to the client but has no evaluation key.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [] }""",
        "The flag defers to the client with no rules.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ null ] }""",
        "The flag has a missing rule.")]
    // Rules.
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "conditions": [ { "type": "context-attribute-is-one-of", "key": "ring", "values": [ "beta" ] } ] } ] }""",
        "A rule has no name.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Beta ring", "conditions": [] } ] }""",
        "Rule 'Beta ring' has no conditions.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Beta ring" } ] }""",
        "Rule 'Beta ring' has no conditions.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Beta ring", "conditions": null } ] }""",
        "Rule 'Beta ring' has no conditions.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Beta ring", "conditions": [ null ] } ] }""",
        "Rule 'Beta ring' has a missing condition.")]
    // Conditions with no usable type. Unlike an unrecognised type, no server version emits these.
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "key": "license", "values": [ "trial" ] } ] } ] }""",
        "A condition is missing a type.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "type": 123, "key": "license", "values": [ "trial" ] } ] } ] }""",
        "A condition is missing a type.")]
    // percentage-by-context.
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Partial rollout", "conditions": [ { "type": "percentage-by-context" } ] } ] }""",
        "A condition is missing a percentage value.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Partial rollout", "conditions": [ { "type": "percentage-by-context", "percentage": 101 } ] } ] }""",
        "A condition has a percentage of 101.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Partial rollout", "conditions": [ { "type": "percentage-by-context", "percentage": -1 } ] } ] }""",
        "A condition has a percentage of -1.")]
    // Attribute conditions.
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "type": "context-attribute-is-one-of", "key": "license" } ] } ] }""",
        "A condition is missing values.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "type": "context-attribute-is-one-of", "key": "license", "values": [] } ] } ] }""",
        "A condition is missing values.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "type": "context-attribute-is-one-of", "key": "license", "values": [ null ] } ] } ] }""",
        "A condition is missing a value.")]
    [InlineData("""{ "slug": "my-feature", "evaluationKey": "evaluation-key", "rules": [ { "name": "Trial licences", "conditions": [ { "type": "context-attribute-is-not-one-of", "values": [ "trial" ] } ] } ] }""",
        "A condition is missing a key.")]
    public void AMalformedFlag_ThrowsAParseError(string flagJson, string expectedProblem)
    {
        var evaluate = () => Flag(flagJson).Evaluate(MatchingContext());

        using var scope = new AssertionScope(expectedProblem);
        var exception = evaluate.Should().Throw<ParseErrorException>().Which;
        exception.ErrorType.Should().Be(ErrorType.ParseError);
        exception.Message.Should().Be(expectedProblem);
    }

    [Fact]
    public void AMalformedRule_FailsTheFlagEvenWhenALaterRuleMatches()
    {
        // The second rule matches, but the first is read before it: a rule the client cannot make sense
        // of is not skipped in favour of the ones that happened to parse.
        const string json = """
            {
                "slug": "my-feature",
                "evaluationKey": "evaluation-key",
                "rules": [
                    { "name": "Trial licences", "conditions": [ { "key": "license", "values": [ "trial" ] } ] },
                    { "name": "Beta ring", "conditions": [ { "type": "context-attribute-is-one-of", "key": "ring", "values": [ "beta" ] } ] }
                ]
            }
            """;

        var evaluate = () => Flag(json).Evaluate(MatchingContext());

        evaluate.Should().Throw<ParseErrorException>()
            .Which.Message.Should().Be("A condition is missing a type.");
    }

    [Fact]
    public void AMalformedRule_BehindAMatchingRule_IsNeverRead()
    {
        // Nothing checks the response up front, so a rule only fails the flag if evaluation reaches it.
        const string json = """
            {
                "slug": "my-feature",
                "evaluationKey": "evaluation-key",
                "rules": [
                    { "name": "Beta ring", "conditions": [ { "type": "context-attribute-is-one-of", "key": "ring", "values": [ "beta" ] } ] },
                    { "name": "Trial licences", "conditions": [ { "key": "license", "values": [ "trial" ] } ] }
                ]
            }
            """;

        var result = Flag(json).Evaluate(MatchingContext());

        using var scope = new AssertionScope();
        result.Value.Should().BeTrue();
        result.Reason.Should().Be("Matched rule 'Beta ring'.");
    }

    [Fact]
    public void AMalformedFlag_DoesNotAffectTheRestOfTheResponse()
    {
        const string json = """
            [
                { "slug": "malformed-feature" },
                { "slug": "well-formed-feature", "value": true, "reason": "The flag is enabled for this environment." }
            ]
            """;

        var flags = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ServerSideEvaluationArray)!;

        using var scope = new AssertionScope();

        var malformed = () => flags[0].Evaluate(MatchingContext());
        malformed.Should().Throw<ParseErrorException>();

        var wellFormed = flags[1].Evaluate(MatchingContext());
        wellFormed.Value.Should().BeTrue();
        wellFormed.ErrorType.Should().Be(ErrorType.None);
        wellFormed.Reason.Should().Be("The flag is enabled for this environment.");
    }
}
