namespace ChartedCode.Sdk.Standards.Tests;

[TestClass]
public sealed class AnalyzerTests
{
	private const string Properties = Projects.NoOutdatedCheck + Projects.NoGitVersioning + Projects.NoBuildPropsCopy;

	[TestMethod]
	public void PackageRulesReportWarnings()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.AsyncMethodWithoutSuffix);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning RCS1046");
	}

	[TestMethod]
	public void EditorConfigOverridesPackageRules()
	{
		var repository = TestRepository.Create();
		repository.WriteFile(".editorconfig", "[*.cs]\ndotnet_diagnostic.RCS1046.severity = none\n");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.AsyncMethodWithoutSuffix);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.DoesNotContain("RCS1046", result.Output);
	}

	[TestMethod]
	public void CodeStyleRulesFromEditorConfigApplyInBuild()
	{
		var repository = TestRepository.Create();
		repository.WriteFile(".editorconfig", "root = true\n\n[*.cs]\ndotnet_style_require_accessibility_modifiers = always\ndotnet_diagnostic.IDE0040.severity = warning\n");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", "namespace Fixture { class Library { } }\n");

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning IDE0040");
	}

	[TestMethod]
	[DataRow("net472", true)]
	[DataRow("netstandard2.0", true)]
	[DataRow("net46", false)]
	public void AnalyzersRunOnlyForNetStandard20CompatibleFrameworks(string targetFramework, bool expectAnalyzers)
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, targetFramework: targetFramework));
		repository.WriteFile("App/Library.cs", Projects.AsyncMethodWithoutSuffix);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.AreEqual(expectAnalyzers, result.Output.Contains("warning RCS1046"), result.Output);
	}

	[TestMethod]
	public void StandardsDoNotFlowThroughProjectReference()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.WriteFile("Downstream/Downstream.csproj", """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
				<ItemGroup><ProjectReference Include="../App/App.csproj" /></ItemGroup>
			</Project>
			""");
		repository.WriteFile("Downstream/Downstream.cs", Projects.AsyncMethodWithoutSuffix.Replace("Library", "Downstream"));

		var result = repository.Dotnet("Downstream", ["build"]).AssertSuccess();

		Assert.DoesNotContain("RCS1046", result.Output);
	}

	[TestMethod]
	public void WrapperPackagePassesStandardsThroughBuildTransitive()
	{
		var repository = TestRepository.Create();
		var wrapperSource = repository.PathOf("wrapper-packages");
		repository.WriteFile("Wrapper/Wrapper.csproj", $"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<TargetFramework>netstandard2.0</TargetFramework>
					<IncludeBuildOutput>false</IncludeBuildOutput>
					<DevelopmentDependency>true</DevelopmentDependency>
					<PackageVersion>1.0.0</PackageVersion>
					<NoWarn>NU5128</NoWarn>
					<RestoreSources>{PackageFixture.PackageSource};https://api.nuget.org/v3/index.json</RestoreSources>
					<RestorePackagesPath>{PackageFixture.PackagesPath}</RestorePackagesPath>
					{Properties}
				</PropertyGroup>
				<ItemGroup>
					<PackageReference Include="ChartedCode.Sdk.Standards" Version="{PackageFixture.PackageVersion}" PrivateAssets="none" />
				</ItemGroup>
			</Project>
			""");
		repository.Dotnet("Wrapper", ["pack", "--output", wrapperSource]).AssertSuccess();
		repository.WriteFile("App/App.csproj", $"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup>
					<TargetFramework>net10.0</TargetFramework>
					<RestoreSources>{wrapperSource};{PackageFixture.PackageSource};https://api.nuget.org/v3/index.json</RestoreSources>
					<RestorePackagesPath>{PackageFixture.PackagesPath}</RestorePackagesPath>
					{Properties}
				</PropertyGroup>
				<ItemGroup>
					<PackageReference Include="Wrapper" Version="1.0.0" PrivateAssets="all" />
				</ItemGroup>
			</Project>
			""");
		repository.WriteFile("App/Library.cs", Projects.AsyncMethodWithoutSuffix);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning RCS1046");
	}
}
