using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Octopus.OpenFeature.Provider.SpecificationTests;

public static class Cases
{
    static readonly string FixtureDirectory = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    static readonly ConcurrentDictionary<string, Fixture> Fixtures = new();

    public static IEnumerable<TheoryDataRow<string, int>> All()
    {
        var fixtureFileNames = Directory.EnumerateFiles(FixtureDirectory, "*.json").Select(Path.GetFileName).OfType<string>().Order();

        foreach (var fixtureFileName in fixtureFileNames)
        {
            var fixture = LoadFixture(fixtureFileName);

            for (var caseIndex = 0; caseIndex < fixture.Cases.Length; caseIndex++)
            {
                yield return new TheoryDataRow<string, int>(fixtureFileName, caseIndex)
                {
                    TestDisplayName = $"{Path.GetFileNameWithoutExtension(fixtureFileName)} - {fixture.Cases[caseIndex].Description}"
                };
            }
        }
    }

    public static Fixture LoadFixture(string fileName) => Fixtures.GetOrAdd(
        fileName,
        static name =>
        {
            var json = File.ReadAllText(Path.Combine(FixtureDirectory, name));
            return JsonSerializer.Deserialize(json, FixtureJsonContext.Default.Fixture)!;
        }
    );
}

public record Fixture(
    JsonElement Response,
    FixtureCase[] Cases
);

public record FixtureCase(
    string Description,
    FixtureConfiguration Configuration,
    FixtureExpected Expected
);

public record FixtureConfiguration(
    string Slug,
    bool DefaultValue,
    Dictionary<string, string?>? Context
);

public record FixtureExpected(
    bool Value,
    string? Reason = null,
    string? ErrorCode = null
);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Fixture))]
sealed partial class FixtureJsonContext : JsonSerializerContext;
