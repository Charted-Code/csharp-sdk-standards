namespace ChartedCode.Sdk.Standards.Tests;

/// <summary>Project file and source templates for consumer projects.</summary>
internal static class Projects
{
	public const string NoOutdatedCheck = "<CheckPackageVersions>false</CheckPackageVersions>";

	public const string NoBuildPropsCopy = "<UseStandardsBuildProps>false</UseStandardsBuildProps>";

	public const string NoGitVersioning = "<UseStandardsGitVersioning>false</UseStandardsGitVersioning>";

	public const string EmptyClass = "namespace Fixture { public class Library { } }\n";

	/// <summary>Has an XML comment, so the documentation file default does not report CS1591.</summary>
	public const string DocumentedClass = "namespace Fixture { /// <summary>Library.</summary>\npublic class Library { } }\n";

	/// <summary>Reports RCS1046, because the asynchronous method name does not end with 'Async'.</summary>
	public const string AsyncMethodWithoutSuffix = "namespace Fixture { public class Library { public async System.Threading.Tasks.Task Run() { await System.Threading.Tasks.Task.Delay(1); } } }\n";

	/// <summary>A project that references the package the way 'dotnet add package' does.</summary>
	public static string Consumer(string properties = "", string items = "", string targetFramework = "net10.0", string packageSource = "", string standardsCheckFor = "none") => $"""
		<Project Sdk="Microsoft.NET.Sdk">
			<PropertyGroup>
				<{(targetFramework.Contains(';') ? "TargetFrameworks" : "TargetFramework")}>{targetFramework}</{(targetFramework.Contains(';') ? "TargetFrameworks" : "TargetFramework")}>
				<RestoreSources>{packageSource}{PackageFixture.PackageSource};https://api.nuget.org/v3/index.json</RestoreSources>
				<RestorePackagesPath>{PackageFixture.PackagesPath}</RestorePackagesPath>
				{properties}
			</PropertyGroup>
			<ItemGroup>
				<PackageReference Include="ChartedCode.Sdk.Standards" Version="{PackageFixture.PackageVersion}" PrivateAssets="all" CheckFor="{standardsCheckFor}" />
				{items}
			</ItemGroup>
		</Project>
		""";
}
