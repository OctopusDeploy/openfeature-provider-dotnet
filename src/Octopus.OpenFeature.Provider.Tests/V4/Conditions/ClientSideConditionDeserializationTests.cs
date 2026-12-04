using System.Text.Json;
using FluentAssertions;
using Octopus.OpenFeature.Provider.V4.Conditions;

namespace Octopus.OpenFeature.Provider.Tests.V4.Conditions;

/// <summary>
/// Polymorphic deserialisation of a single condition. Uses <see cref="ProviderJsonContext"/>, as
/// the provider client does; whole responses are covered by
/// <see cref="V4.ServerSideEvaluationDeserializationTests"/>.
/// </summary>
public class ClientSideConditionDeserializationTests
{
    [Fact]
    public void PercentageByContextCondition_DeserialisesToConcreteType()
    {
        const string json = """{ "type": "percentage-by-context", "percentage": 50 }""";

        var condition = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideCondition);

        var percentage = condition.Should().BeOfType<PercentageByContextCondition>().Subject;
        percentage.Percentage.Should().Be(50);
    }

    [Fact]
    public void ContextAttributeIsOneOfCondition_DeserialisesToConcreteType()
    {
        const string json = """{ "type": "context-attribute-is-one-of", "key": "user-id", "values": ["1234", "5678"] }""";

        var condition = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideCondition);

        var isOneOf = condition.Should().BeOfType<ContextAttributeIsOneOfCondition>().Subject;
        isOneOf.Key.Should().Be("user-id");
        isOneOf.Values.Should().Equal("1234", "5678");
    }

    [Fact]
    public void ContextAttributeIsNotOneOfCondition_DeserialisesToConcreteType()
    {
        const string json = """{ "type": "context-attribute-is-not-one-of", "key": "region", "values": ["us", "eu"] }""";

        var condition = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideCondition);

        var isNotOneOf = condition.Should().BeOfType<ContextAttributeIsNotOneOfCondition>().Subject;
        isNotOneOf.Key.Should().Be("region");
        isNotOneOf.Values.Should().Equal("us", "eu");
    }

    [Fact]
    public void MixedConditionArray_DeserialisesEachToItsConcreteType()
    {
        const string json = """
            [
                { "type": "percentage-by-context", "percentage": 25 },
                { "type": "context-attribute-is-one-of", "key": "user-id", "values": ["1234"] },
                { "type": "context-attribute-is-not-one-of", "key": "region", "values": ["au"] }
            ]
            """;

        var conditions = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideConditionArray);

        conditions.Should().HaveCount(3);
        conditions![0].Should().BeOfType<PercentageByContextCondition>();
        conditions[1].Should().BeOfType<ContextAttributeIsOneOfCondition>();
        conditions[2].Should().BeOfType<ContextAttributeIsNotOneOfCondition>();
    }

    [Fact]
    public void UnknownConditionType_DeserialisesToUnknownConditionInsteadOfThrowing()
    {
        const string json = """{ "type": "not-a-real-condition", "percentage": 50 }""";

        var condition = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideCondition);

        var unknown = condition.Should().BeOfType<UnknownCondition>().Subject;
        unknown.Type.Should().Be("not-a-real-condition");
    }

    [Fact]
    public void ConditionWithoutTypeDiscriminator_DeserialisesToUnknownCondition()
    {
        const string json = """{ "percentage": 50 }""";

        var condition = JsonSerializer.Deserialize(json, ProviderJsonContext.Default.ClientSideCondition);

        var unknown = condition.Should().BeOfType<UnknownCondition>().Subject;
        unknown.Type.Should().BeNull();
    }
}
