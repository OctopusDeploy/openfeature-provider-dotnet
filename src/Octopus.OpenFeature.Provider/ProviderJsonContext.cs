using System.Text.Json;
using System.Text.Json.Serialization;
using Octopus.OpenFeature.Provider.V4;
using Octopus.OpenFeature.Provider.V4.Conditions;

namespace Octopus.OpenFeature.Provider;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ServerSideEvaluation[]))]
[JsonSerializable(typeof(FeatureFlagApiClient.FeatureCheck))]
[JsonSerializable(typeof(PercentageByContextCondition))]
[JsonSerializable(typeof(ContextAttributeIsOneOfCondition))]
[JsonSerializable(typeof(ContextAttributeIsNotOneOfCondition))]
internal sealed partial class ProviderJsonContext : JsonSerializerContext;
