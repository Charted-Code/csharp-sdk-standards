# C# Standards SDK

[![Build](https://github.com/Charted-Code/csharp-sdk-standards/actions/workflows/build.yml/badge.svg?branch=master)](https://github.com/Charted-Code/csharp-sdk-standards/actions/workflows/build.yml)
[![NuGet](https://img.shields.io/nuget/v/ChartedCode.Sdk.Standards.svg)](https://www.nuget.org/packages/ChartedCode.Sdk.Standards)
[![NuGet downloads](https://img.shields.io/nuget/dt/ChartedCode.Sdk.Standards.svg)](https://www.nuget.org/packages/ChartedCode.Sdk.Standards)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/Charted-Code/csharp-sdk-standards/blob/master/LICENSE.md)

```bash
dotnet add package ChartedCode.Sdk.Standards
```

> NOTE: `dotnet add package` adds the reference with `PrivateAssets="all"`. Keep that setting. The standards are meant only for the project that references the package. Without `PrivateAssets="all"`, a library that you pack lists this package as a dependency, and projects that use your library also get these standards.
> 
> For a wrapper package to pass the standards on, on purpose. Reference this package from the wrapper with `PrivateAssets="none"`.

See the **[releases](https://github.com/Charted-Code/csharp-sdk-standards/releases)** page for version and change information.

## Compatibility

| netstandard2.0 |
| -------------- |

The package targets `netstandard2.0`. It contains no assemblies. The target framework only selects which projects get the Roslynator analyzer packages.

| Item                                      | Support                                                                                                                         |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------- |
| Projects that get all features            | Target frameworks compatible with .NET Standard 2.0                                                                             |
| Projects that get the build features only | Older target frameworks, for example `net46` or `netstandard1.6`. Restore succeeds, but the Roslynator analyzers are not added. |
| .NET SDK                                  | Only make efforts to keep .NET SDK compatibility with active or LTS versions.                                                   |
| Analyzers                                 | Using Roslynator 5.0.1                                                                                                          |

## Features

### **- Package Lock and NuGet Audit**

Restore reads lock file settings before it loads package props, so these settings must be in a `Directory.Build.props` file.

When the project does not have a `Directory.Build.props` file, the first build copies [the template](https://github.com/Charted-Code/csharp-sdk-standards/blob/master/src/ChartedCode.Sdk.Standards/props/Directory.Build.props) into the git root (or into the project directory when not using git). Commit the new file. It applies from the next restore. The template:

- Sets `RestorePackagesWithLockFile` to `true` for all projects, to enable the NuGet `packages.lock.json` file. This prevents unvetted dependency changes.
- Sets `RestoreLockedMode` to `true` in a CI environment.
- Sets `RestoreForceEvaluate` to `true` outside CI, unless `Offline` is `true`. Each local restore looks up the newest version for floating versions such as `1.*` and updates the lock file. It is not set in CI, because it would re-resolve and rewrite the lock file even in locked mode. NuGet caches feed responses for 30 minutes by default, so a new version on a remote feed can take that long to appear.
- Sets `NuGetAudit` to `true` and `NuGetAuditMode` to `all`, so restore also reports vulnerable transitive packages. Without this setting, the SDK checks transitive packages only for .NET 10 and later target frameworks.

The package never changes an existing `Directory.Build.props`. If the existing file does not enable lock files, the build shows warning `NO_LOCK_FILE`. Copy the settings from the template into your file to fix it.

Audit warnings (`NU1901` to `NU1904`) become errors under `-warnaserror`, also when a vulnerability is published for a package that did not change. This is intentional: update the package, or suppress one advisory with a `NuGetAuditSuppress` item.

Disable this feature by setting `UseStandardsBuildProps` to `false`.

### **- CI Detection**

A CI environment is one where the `CI` environment variable has a value other than `false`, `0`, `n`, or `no`. CI systems that do not set `CI` are also detected, with the same variables as Microsoft's `DotNet.ReproducibleBuilds` package: Azure Pipelines (`TF_BUILD`), GitHub Actions (`GITHUB_ACTIONS`), AppVeyor, Travis CI, CircleCI, AWS CodeBuild, Jenkins, Google Cloud Build, TeamCity, and JetBrains Space. Set `CI` to `false` to build as a local build on any of them.

In a CI environment, the template enables locked restore, and the package sets `ContinuousIntegrationBuild` and `DeterministicSourcePaths` and makes git versioning errors fail the build.

### **- Git Versioning**

Automatically generate the `Version` property based upon the Git Tag Version. When the version tag is not on the current commit, the short commit hash is appended as a pre-release suffix (for example `1.2.0-x6b6f341`). Other tags on the commit, such as another component's prefix tag, do not count. The commit hash is available in the `GitCommitHash` and `GitCommitHashShort` properties.

- Each git command times out after `StandardsGitTimeout` milliseconds (default 10000). When a git command fails or times out, or the project is not in a git repository, a CI build fails with error `GIT_VERSION_FAILED`, because the version would be wrong. A local build shows a message instead.
- Reports build messages, not warnings, so builds that use `-warnaserror` do not fail.
- Version tags start with a number or `v`, followed by a dot: `1.2`, `1.2.3`, `v1.2.3`, or `1.2.3-rc1`. Other tags, such as `deployed-prod` or `2024-release`, are ignored.

**Shallow clones:** a shallow clone has no tags, so the version is `0.0.0` with the commit hash. `actions/checkout` makes a shallow clone by default. Fetch the full history. A treeless clone (`filter: tree:0`) gets all commits and tags without the file contents of old commits:

```yaml
- uses: actions/checkout@v7
  with:
    fetch-depth: 0
    filter: tree:0
```

Disable by setting `UseStandardsGitVersioning` to `false`

Additionally, support having prefixed tags trimmed by setting `StandardsGitTagPrefix` to the prefix value. Useful for monorepos with multiple tagging schemes. The prefix may not contain any hyphens (`-`) as that is the tag delimiter character. When no tag with the prefix exists, the newest version tag without a prefix is used, and tags with other prefixes are ignored. To start a version line for the prefix, add a prefix tag (example: `git tag myprefix-0.0.0-pre`).

### **- Code Standards Rules**

Using [Roslynator](https://github.com/dotnet/roslynator) analyzers. The package passes the analyzers on to your project and configures them with a [global AnalyzerConfig file](https://github.com/Charted-Code/csharp-sdk-standards/blob/master/src/ChartedCode.Sdk.Standards/build/ChartedCode.Sdk.Standards.globalconfig). Builds show warnings or errors based on best practices or standards here at Charted Code.

`EnforceCodeStyleInBuild` is `true` by default, so code style (`IDE`) rules that your `.editorconfig` sets to `warning` or `error` also apply in command line and CI builds. Code style rules have no build severity by default, so this adds no warnings until you configure them. Set `EnforceCodeStyleInBuild` to `false` to turn it off.

The analyzers run during build. To show them in the VS Code editor with C# Dev Kit, set `dotnet.backgroundAnalysis.analyzerDiagnosticsScope` to `openFiles` or `fullSolution`.

#### Rule Override (per Project)

Settings in your own `.editorconfig` or `.globalconfig` file override the package settings. Example `.editorconfig`:

```ini
[*.cs]
# Turn off a rule
dotnet_diagnostic.RCS1046.severity = none
# Opt in to a rule that is off by default: suggest adding ConfigureAwait(false), for library code
dotnet_diagnostic.RCS1090.severity = suggestion
roslynator_configure_await = true
```

See the [Roslynator analyzers](https://josefpihrt.github.io/docs/roslynator/analyzers) for the rules and their options.

### **- Outdated Packages Check**

Before build, checks for outdated versions of package references.  The default setting just checks packages for newer minor or patch versions. Editor design-time builds skip the check.

The default check level can be changed with property `CheckForDefault`.  Can be set to `latest`, `minor` (default), `patch`, or `none` to disable default checking.

Add the `CheckFor` attribute to `PackageReference` nodes to explicitly check at a certain level. It overrides `CheckForDefault`. Can be set to `latest` for any higher version, `minor` for higher same major version, `patch` for higher same major and minor version, or `none` to prevent check.  Example:

```xml
  <PackageReference Include="Newtonsoft.Json" Version="12.0.1" CheckFor="latest" />
```

With [Central Package Management](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management), put `CheckFor` on the `PackageReference` in the project file. A `CheckFor` attribute on a `PackageVersion` item in `Directory.Packages.props` has no effect.

The property `CheckPackageVersions` can be set to `warn` (default), `error`, or `false` to disable all package checking.

The `OUTDATED` and `NO_LOCK_FILE` warnings stay warnings under `-warnaserror`, because they do not come from a code change: a newer package was published, or this package was upgraded. Without this, a commit that built yesterday could fail today. To make them errors anyway, use `CheckPackageVersions=error`, `-warnaserror:OUTDATED`, or `MSBuildWarningsAsErrors`.

The check runs once per project. In a project with several target frameworks, it runs in the outer build and includes the references of every target framework, so building a single target framework with `-f` skips it. Packages whose newest version is "Not found at the sources" are not reported.

The result is cached in `obj/chartedcode-outdated-packages.txt` and reused for `CheckPackageCacheHours` hours (default 24), until the package references or the check levels change. A cached result still reports its warnings. `clean` deletes the cache. Set `CheckPackageCacheHours` to `0` to check on every build. A failed check, for example when a package source is offline, is not cached.

When `dotnet list package` fails or times out, for example because a package source is offline or needs sign-in, the build shows warning `OUTDATED_CHECK_FAILED`. It also stays a warning under `-warnaserror`.

> If you are encountering timeouts on the outdated package check, increase the `CheckPackageTimeout` property value (default 30000 milliseconds). The check runs `dotnet list package` with the same .NET host that runs the build.

### **- Packaging Defaults**

Sets these defaults so packages include debug and source information on every NuGet feed, including GitHub Packages:

- `DebugType` is `embedded`. The PDB is inside the assembly, so a separate `.pdb` file or symbol package is not needed. GitHub Packages does not accept symbol packages (`.snupkg`).
- `PublishRepositoryUrl` is `true`.
- `EmbedUntrackedSources` is `true`.
- `GenerateDocumentationFile` is `true`, except in test projects. The build makes the XML documentation file for IntelliSense, and pack includes it. This also turns on warning `CS1591` for public members without XML comments, but only in libraries: applications (an `OutputType` other than `Library`) keep the file, which OpenAPI tools read, without `CS1591`. For other projects that do not need it, set `GenerateDocumentationFile` to `false`, or add `CS1591` to `NoWarn`. A test project is one where `IsTestProject` is `true`, as Microsoft.NET.Test.Sdk and MSTest.Sdk set it. To build the file in a test project, set `GenerateDocumentationFile` to `true` in a `Directory.Build.props` file, which loads before this package.
- `EnablePackageValidation` is `true`. Pack checks that the API of each target framework in the package is compatible with the others, and fails with a `CP` error when it is not. To also compare with an earlier release, see [Package validation baseline](#package-validation-baseline).
- Pack shows warning `PACKAGE_METADATA` when the package has no repository URL. GitHub Packages uses it to link the package to its repository. With a git remote, Source Link sets it. Set `CheckPackageMetadata` to `false` to turn off the check.
- `CopyDebugSymbolFilesFromPackages` is `true`. The build copies the `.pdb` files of referenced packages to the output, so stack traces show their line numbers.
- `Deterministic` is `true`.
- `ContinuousIntegrationBuild` and `DeterministicSourcePaths` are `true` in a CI environment.

These defaults are set before the SDK defaults, so they apply to all projects. Set any of these properties in your project file to override it. To disable all of them, set `UseStandardsPackaging` to `false` in a `Directory.Build.props` file. The package reads this property before the project file loads.

**Symbol packages (`.snupkg`):** an embedded PDB leaves no `.pdb` file for a symbol package. If a project sets `IncludeSymbols` to `true` with `SymbolPackageFormat` `snupkg`, pack fails with error `EMBEDDED_PDB_SNUPKG`. To publish a `.snupkg`, for example to nuget.org, set `DebugType` to `portable` in that project.

**Separate `.pdb` file:** when a project sets `DebugType` to `portable` (or another type that makes a `.pdb` file) and `IncludeSymbols` is not `true`, pack puts the `.pdb` in the package next to the `.dll`. Consumers get line numbers from this `.pdb` only when `CopyDebugSymbolFilesFromPackages` is `true`, which this package sets by default. With the embedded default, all consumers get line numbers.

#### What the PDB contains

The PDB lets debuggers and stack traces show file names, line numbers, and local variable names. It contains:

- The source file paths. A CI build records repository-relative paths (`/_/src/...`). A local build records absolute paths, which can include your user name. Publish packages only from CI.
- Line numbers and local variable names.
- The Source Link repository URL and commit. `PublishRepositoryUrl` also puts these in the package. A private repository still requires sign-in to read the source.
- The full text of generated source files that are not in source control (`EmbedUntrackedSources`), such as source generator output. Do not compile secrets into code: a secret in code is also in the assembly, with or without a PDB.

The PDB does not contain the source files that are in source control. Source Link points the debugger to them. Decompilers can show the types, methods, and string literals of any assembly without a PDB.

Production builds use the same defaults. The build does not know the environment where the assembly will run, and one build output can go to all environments. To build an assembly without debug information, set `DebugType` to `none` in the project file.

#### Recommended: Source Link

Use [Source Link](https://learn.microsoft.com/en-us/dotnet/standard/library-guidance/sourcelink) with this package, so debuggers can download the exact source of a package from the repository. The embedded PDB carries the Source Link data, and `PublishRepositoryUrl` and `ContinuousIntegrationBuild` make the package point to the right commit with stable paths.

- The .NET 8 and later SDK includes Source Link for GitHub, GitLab, Azure Repos, and Bitbucket. Nothing else is needed for repositories on those hosts.
- For other hosts, add the matching package, for example `Microsoft.SourceLink.Gitea`, with `PrivateAssets="all"`.
- To check a package, open it in [NuGet Package Explorer](https://github.com/NuGetPackageExplorer/NuGetPackageExplorer). Its health panel shows whether Source Link and deterministic builds are valid.

## Recommended Settings

These settings are not defaults, because they change code or add many warnings. Consider them for each repository.

| Setting | Effect |
|---|---|
| `<Nullable>enable</Nullable>` | Nullable reference type warnings. |
| `<AnalysisLevel>latest-recommended</AnalysisLevel>` | More .NET code quality (`CA`) rules as warnings. |
| `-warnaserror` in CI builds | Warnings fail the build. `OUTDATED`, `OUTDATED_CHECK_FAILED`, and `NO_LOCK_FILE` stay warnings. |
| `dotnet restore -warnaserror:NU1901,NU1902,NU1903,NU1904` in CI | Restore fails on any vulnerable package, also a transitive one. Only the audit warnings become errors. `dotnet list package --vulnerable` does not fail when it finds a vulnerability. |
| `Microsoft.CodeAnalysis.PublicApiAnalyzers` package | Records the public API in `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, and warns about every API change. Unlike the package validation baseline, it needs no package feed. |
| `<IsAotCompatible>true</IsAotCompatible>` | Trimming and native AOT analyzers for libraries. They need a `net8.0` or later target framework. A library that targets only `netstandard2.0` gets warning `NETSDK1210`; add a `net8.0` target framework, or set it only for that target framework. |
| [Central Package Management](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management) | One version of each package for all projects, in `Directory.Packages.props`. |
| `Microsoft.Sbom.Targets` package with `<GenerateSBOM>true</GenerateSBOM>` | Pack adds a software bill of materials (SBOM) to the package. |

### Package validation baseline

With a baseline, pack compares the new package with an earlier release from the package feed. A removed or changed public API then fails pack (`CP` errors) before a breaking release is published.

Restore downloads the baseline package, and restore does not load the props of this package. So `EnablePackageValidation` and `PackageValidationBaselineVersion` must come from the project file, a `Directory.Build.props` file, or the command line. To use the previous version tag in GitHub Actions, set them as environment variables after a full-history checkout. MSBuild reads environment variables as properties, so they apply to restore and pack:

```yaml
- name: Package validation baseline
  shell: bash
  run: |
    echo "EnablePackageValidation=true" >> "$GITHUB_ENV"
    echo "PackageValidationBaselineVersion=$(git describe --tags --abbrev=0 --match '[0-9]*' --match 'v[0-9]*' HEAD^ 2>/dev/null | sed 's/^[vV]//')" >> "$GITHUB_ENV"
```

- `HEAD^` gives the previous release also on a release commit, which has the new tag on `HEAD`.
- Before the first release there is no tag, the value is empty, and pack does not compare.
- Each packable project must exist in the feed at that version. Restore fails when it does not.
- For an intentional breaking change, build once with `-p:ApiCompatGenerateSuppressionFile=true` and commit the `CompatibilitySuppressions.xml` file.

## Upgrading from 3.x to 4.x

- **Analyzers:** Roslynator is pinned to 5.0.1 (was floating `4.*`). Roslynator 5 removed some obsolete rules; see the [Roslynator changelog](https://github.com/dotnet/roslynator/blob/main/CHANGELOG.md).
- **Rules:** The rules moved from a ruleset to a global AnalyzerConfig file. Move rule overrides from a `CodeAnalysisRuleSet` file to `.editorconfig`.
- **Lock files and audit:** The settings moved to `Directory.Build.props`, which the first build creates when the project has none. 3.x set them in the package, so they did not apply to the first restore of a clean checkout, and `CheckPackageVersions=false` also turned off lock files. 3.x was meant to enable lock files only for applications, but it checked `OutputType` before the project set it, so it enabled them for libraries too. 4.x enables them for all projects on purpose. If you already have a `Directory.Build.props` without lock files enabled, the build shows warning `NO_LOCK_FILE`. `RestoreForceEvaluate` now applies only outside CI, so CI keeps the locked versions. The template sets `NuGetAuditMode` to `all`; add it to your own `Directory.Build.props` to also audit transitive packages.
- **CI detection:** `CI=false`, `0`, `n`, or `no` no longer counts as a CI environment. Azure Pipelines, Jenkins, TeamCity, and other CI systems that do not set `CI` are now detected. The template has the same detection; copy it into a `Directory.Build.props` that you already have.
- **Versioning:**
  - Version messages are no longer warnings.
  - The commit hash is no longer appended to `Description`.
  - Git commands time out after `StandardsGitTimeout` milliseconds. A failed or timed-out git command fails a CI build with error `GIT_VERSION_FAILED`.
  - The commit hash suffix is dropped only when the chosen version tag is on the current commit. In 3.x, any tag on the commit dropped it, so a commit with only another component's tag got the same version as an earlier release.
  - Version tags start with a number or `v`, followed by a dot (`1.2`, `v1.2.3`). In 3.x, a nearer tag such as `deployed-prod` or `2024-release` became the version, which was wrong or failed the build.
  - A shallow clone now shows a message that explains the `0.0.0` version. Use `fetch-depth: 0` in CI; see [Git Versioning](#--git-versioning).
  - A CI build that is not in a git repository fails with `GIT_VERSION_FAILED`. Set `UseStandardsGitVersioning` to `false` for builds from a source archive.
- **Packaging:** Projects build with an embedded PDB by default. Projects that publish a `.snupkg` must set `DebugType` to `portable`; see [Packaging Defaults](#--packaging-defaults). `PublishRepositoryUrl` is `true`, and `ContinuousIntegrationBuild` is `true` in CI.
  - Projects other than test projects now build an XML documentation file by default, so public members without XML comments show warning `CS1591`. With `-warnaserror`, these warnings fail the build. Add XML comments, or set `GenerateDocumentationFile` to `false` or add `CS1591` to `NoWarn` in projects that do not need documentation.
  - Pack validates the API of each target framework (`EnablePackageValidation`). A package whose target frameworks have different APIs now fails pack with a `CP` error. Fix the API, or set `EnablePackageValidation` to `false`.
  - The build copies `.pdb` files from referenced packages to the output (`CopyDebugSymbolFilesFromPackages`).
  - Applications build the XML documentation file without `CS1591`.
  - Pack warns with `PACKAGE_METADATA` when the package has no repository URL.
- **Code style:** `EnforceCodeStyleInBuild` is `true`, so `IDE` rules that your `.editorconfig` sets to `warning` or `error` now also apply in command line and CI builds.
- **Outdated packages check:**
  - The check works with the .NET 10 and later SDKs.
  - It adds the `patch` level.
  - A `CheckFor` attribute now always overrides `CheckForDefault`.
  - Results are cached for `CheckPackageCacheHours` hours (default 24).
  - Multi-target projects are checked once, not once per target framework.
  - Packages "Not found at the sources" are no longer reported.
  - Editor design-time builds skip the check.
  - `OUTDATED` stays a warning under `-warnaserror`. Use `CheckPackageVersions=error` or `-warnaserror:OUTDATED` to keep failing the build.
  - A failed check shows warning `OUTDATED_CHECK_FAILED`, which also stays a warning under `-warnaserror`.
- **Transitive standards:** The package now has a `buildTransitive` folder. Keep `PrivateAssets="all"` on the reference. See the installation notes at the top of this file.

----

## Contributing

See [CONTRIBUTING.md](https://github.com/Charted-Code/csharp-sdk-standards/blob/master/CONTRIBUTING.md) for build and release steps.
