using System.Reflection;
using System.Runtime.Versioning;

namespace Octopus.OpenFeature.Provider.Tests;

public class ProviderBuildUnderTestTests
{
    const string ExpectedTargetFrameworkVariable = "EXPECTED_PROVIDER_TARGET_FRAMEWORK";

    [Fact]
    public void TheProviderBuildLoaded_IsTheOneTheTestRunExpects()
    {
        var expectedTargetFramework = Environment.GetEnvironmentVariable(ExpectedTargetFrameworkVariable) ?? "net10.0";
        var expectedFrameworkName = expectedTargetFramework switch
        {
            "net10.0" => ".NETCoreApp,Version=v10.0",
            "netstandard2.0" => ".NETStandard,Version=v2.0",
            _ => throw new InvalidOperationException($"{ExpectedTargetFrameworkVariable} is '{expectedTargetFramework}', which is not a framework the provider builds for.")
        };

        var loadedFrameworkName = typeof(OctopusFeatureProvider).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

        Assert.True(
            loadedFrameworkName == expectedFrameworkName,
            $"Expected the provider's {expectedTargetFramework} build ({expectedFrameworkName}) but the tests loaded {loadedFrameworkName}. "
            + $"To test the netstandard2.0 build, pass -p:ProviderTargetFramework=netstandard2.0 to dotnet test and set {ExpectedTargetFrameworkVariable}=netstandard2.0. "
            + "To test the net10.0 build, leave both unset.");
    }
}
