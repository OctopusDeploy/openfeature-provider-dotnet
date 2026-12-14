namespace Octopus.OpenFeature.Provider.Tests;

/// <summary>
/// Runs test classes that use the global OpenFeature API one at a time, because they shut it down after each test.
/// </summary>
[CollectionDefinition(Name)]
public class OpenFeatureApiCollection
{
    public const string Name = "OpenFeature API";
}
