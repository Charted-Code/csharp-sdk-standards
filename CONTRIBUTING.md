# Contributing

## Development Requirements

- The .NET SDK version in [global.json](./global.json) (.NET 10 or a later feature band).

## Build

```bash
dotnet build
dotnet pack --output .
```

To test a change in another project, pack this repository and add the output folder as a package source in that project.

## Test

```bash
dotnet test
```

The tests in [test/ChartedCode.Sdk.Standards.Tests](./test/ChartedCode.Sdk.Standards.Tests) pack the package once, then build small consumer projects in temporary git repositories. They check the outdated package check, git versioning, the `Directory.Build.props` copy, the analyzers, and the packaging defaults. They need `git` on the `PATH` and network access to nuget.org. The tests that use a fake `git` shell script are skipped on Windows.

## Dependencies

Package versions are pinned and recorded in `packages.lock.json`. Dependabot proposes version updates for NuGet packages and GitHub Actions.

## Create a Release

The project uses `semver` without the `v`. Use a pre-release identifier for releases from branches other than `master`.

```bash
# master
1.0.0

# develop
1.1.0-rc

# (all else)
1.1.1-pre
```

Create a release in GitHub. The release starts the GitHub Actions release workflow.

## Deploy

The release workflow pushes the package to GitHub Packages and nuget.org.
