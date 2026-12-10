# Contributing

Thanks for your interest in contributing to the Octopus Deploy OpenFeature provider. This guide covers what you need to get a change merged.

## Before you start

- **Bugs and feature requests:** Open a [GitHub issue](../../issues). Include the provider version, your runtime version, and a minimal reproduction if you can.
- **Larger changes:** Open an issue to discuss the change before you start. This saves you from writing code we can't accept.
- **Security vulnerabilities:** Don't open a public issue. Follow our [security policy](https://github.com/OctopusDeploy/.github/blob/main/SECURITY.md) instead.

### Changes to evaluation behavior

Octopus maintains OpenFeature providers for several languages, and they all need to evaluate flags the same way. The expected behavior is defined in the shared [openfeature-provider-specification](https://github.com/OctopusDeploy/openfeature-provider-specification) repository, which is included here as a Git submodule in `specification/`. Every provider runs its fixtures as tests.

If your change affects how flags are evaluated (conditions, rollouts, reasons, or how responses are parsed):

1. Propose the change in the specification repository first.
2. Once it's merged there, update the `specification` submodule in this repository and implement the change.

Bug fixes that bring this provider in line with the existing specification don't need a specification change.

## Getting the code

The tests depend on the specification submodule, so clone with submodules:

```bash
git clone --recurse-submodules https://github.com/OctopusDeploy/openfeature-provider-dotnet.git
```

If you've already cloned without submodules:

```bash
git submodule update --init
```

## Building and testing

### Prerequisites

- The .NET SDK version in [`global.json`](global.json). Later feature bands of the same major version also work.

The library builds for both `netstandard2.0` and `net10.0`. Both builds share the same code, so avoid APIs that aren't available in `netstandard2.0`.

### Commands

Run these from the `src` directory:

```bash
cd src
dotnet build Octopus.OpenFeature.sln
dotnet test --solution Octopus.OpenFeature.sln
```

The specification fixtures run as part of the `Octopus.OpenFeature.Provider.SpecificationTests` project.

By default the tests run against the library's `net10.0` build. CI also runs them against the `netstandard2.0` build, which is the one apps on .NET Framework or .NET 9 and earlier load. To do the same locally:

```bash
cd src
EXPECTED_PROVIDER_TARGET_FRAMEWORK=netstandard2.0 dotnet test --solution Octopus.OpenFeature.sln -p:ProviderTargetFramework=netstandard2.0
```

`ProviderTargetFramework` chooses the build the test projects reference. `EXPECTED_PROVIDER_TARGET_FRAMEWORK` tells the tests which build to expect, so the run fails if it loads a different one.

### Native AOT and trimming

The `net10.0` build supports trimming and Native AOT. To keep it that way:

- Read API JSON only through `ProviderJsonContext`, the source-generated `JsonSerializerContext`. If you add a type the provider deserializes from an API response, register it there with `[JsonSerializable]`.
- Trim and AOT analyser diagnostics are errors in the library, so code that isn't safe for trimming or Native AOT fails the build.

The specification tests project sets `PublishAot`, so even `dotnet test` runs it with Native AOT's runtime settings, such as reflection-based JSON serialization being turned off. CI also publishes it as a Native AOT executable and runs it. That project sets `IlcTreatWarningsAsErrors`, so any warning from the Native AOT compiler fails the publish, including trim and AOT warnings from dependencies.

To run the AOT specification tests locally, you need the [Native AOT prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/#prerequisites) for your platform. On Linux, that's `clang` and `zlib1g-dev`:

```bash
sudo apt-get install -y clang zlib1g-dev
```

Then publish and run the tests, replacing `linux-x64` with your platform's [runtime identifier](https://learn.microsoft.com/en-us/dotnet/core/rid-catalog) if needed:

```bash
cd src
dotnet publish Octopus.OpenFeature.Provider.SpecificationTests --configuration Release --runtime linux-x64 --output ../artifacts/specification-tests-aot
../artifacts/specification-tests-aot/Octopus.OpenFeature.Provider.SpecificationTests
```

### Formatting

Formatting follows [`.editorconfig`](.editorconfig) and is checked on every pull request. To fix formatting before you push:

```bash
cd src
dotnet format
```

To run the same check as CI:

```bash
cd src
dotnet format --verify-no-changes
```

## Making a pull request

1. Fork the repository and create a branch from `main`.
1. Make your change, with tests. New behavior needs new tests, and bug fixes need a test that fails without the fix.
1. Make sure the build, tests, and formatting checks pass locally.
1. Open a pull request against `main`.

### Pull request titles

We use [Conventional Commits](https://www.conventionalcommits.org/) for **pull request titles**, and a check validates the title on every pull request. Pull requests are squash merged, so the title becomes the commit message on `main`. [Release Please](https://github.com/googleapis/release-please) uses it to decide the next version and write the changelog.

| Title | Effect on the next release |
| --- | --- |
| `fix: handle missing slug in evaluation response` | Patch version bump, listed under Bug Fixes |
| `feat: support custom HTTP timeout` | Minor version bump, listed under Features |
| `feat!: remove deprecated constructor` | Major version bump, listed under Breaking Changes |
| `chore:`, `docs:`, `test:`, `ci:`, `refactor:`, `build:` | No release on its own |

Write the title for someone reading the changelog. It's what users will see.

Don't edit version numbers or `CHANGELOG.md` by hand. Release Please manages both.

### Review

A member of the owning team reviews every pull request (see `CODEOWNERS`). CI builds and tests every pull request, including those from forks. Fork builds don't publish any packages.

## Releases

Maintainers handle releases. If you're curious how it works, see [RELEASING.md](RELEASING.md).

## License

By contributing, you agree that your contributions are licensed under the [Apache License 2.0](LICENSE), the same license that covers this project.
