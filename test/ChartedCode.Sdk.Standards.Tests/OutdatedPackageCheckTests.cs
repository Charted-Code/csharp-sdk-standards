using System.Text.RegularExpressions;

namespace ChartedCode.Sdk.Standards.Tests;

[TestClass]
public sealed class OutdatedPackageCheckTests
{
	// Old versions whose newest minor and patch releases will not change.
	private const string OutdatedPackages = """
		<PackageReference Include="Newtonsoft.Json" Version="12.0.1" />
		<PackageReference Include="Serilog" Version="2.10.0" CheckFor="latest" />
		<PackageReference Include="Dapper" Version="2.0.4" CheckFor="patch" />
		<PackageReference Include="Polly" Version="7.0.0" CheckFor="none" />
		""";

	[TestMethod]
	public void ReportsEachPackageAtItsCheckForLevel()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, OutdatedPackages));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning OUTDATED: Using package Newtonsoft.Json 12.0.1, Latest 12.0.3");
		StringAssert.Contains(result.Output, "warning OUTDATED: Using package Dapper 2.0.4, Latest 2.0.");
		StringAssert.Matches(result.Output, new Regex(@"warning OUTDATED: Using package Serilog 2\.10\.0, Latest [3-9]"));
		Assert.DoesNotContain("Using package Polly", result.Output);
		// One 'dotnet list' run per level, without the extra restore that the .NET 10 SDK adds by default.
		Assert.AreEqual(3, CountListRuns(result.Output), result.Output);
	}

	[TestMethod]
	public void CheckForAttributeOverridesCheckForDefault()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning + "<CheckForDefault>latest</CheckForDefault>", OutdatedPackages));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		StringAssert.Matches(result.Output, new Regex(@"warning OUTDATED: Using package Newtonsoft\.Json 12\.0\.1, Latest 1[3-9]"));
		StringAssert.Contains(result.Output, "warning OUTDATED: Using package Dapper 2.0.4, Latest 2.0.");
		Assert.DoesNotContain("Using package Polly", result.Output);
	}

	[TestMethod]
	public void CheckPackageVersionsFalseSkipsTheCheck()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning + Projects.NoOutdatedCheck, OutdatedPackages));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		Assert.DoesNotContain("OUTDATED", result.Output);
		Assert.DoesNotContain(" list package --outdated", result.Output);
	}

	[TestMethod]
	public void ResultIsReusedUntilThePackagesChange()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, """<PackageReference Include="Newtonsoft.Json" Version="12.0.1" />"""));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var first = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();
		Assert.AreEqual(1, CountListRuns(first.Output), first.Output);

		var second = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();
		Assert.AreEqual(0, CountListRuns(second.Output), second.Output);
		StringAssert.Contains(second.Output, "warning OUTDATED: Using package Newtonsoft.Json 12.0.1, Latest 12.0.3");

		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, """<PackageReference Include="Newtonsoft.Json" Version="12.0.2" />"""));
		var third = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();
		Assert.AreEqual(1, CountListRuns(third.Output), third.Output);
		StringAssert.Contains(third.Output, "warning OUTDATED: Using package Newtonsoft.Json 12.0.2, Latest 12.0.3");
	}

	[TestMethod]
	public void CacheHoursZeroChecksEveryBuild()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning + "<CheckPackageCacheHours>0</CheckPackageCacheHours>", """<PackageReference Include="Newtonsoft.Json" Version="12.0.1" />"""));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		repository.Dotnet("App", ["build"]).AssertSuccess();
		var second = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		Assert.AreEqual(1, CountListRuns(second.Output), second.Output);
		Assert.IsFalse(File.Exists(repository.PathOf("App/obj/chartedcode-outdated-packages.txt")));
	}

	[TestMethod]
	public void MultiTargetProjectIsCheckedOnce()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, """<PackageReference Include="Newtonsoft.Json" Version="12.0.1" />""", targetFramework: "net8.0;net10.0"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		Assert.AreEqual(1, CountListRuns(result.Output), result.Output);
		var warnings = result.Output.Split('\n').Where(line => line.Contains("warning OUTDATED")).ToList();
		Assert.IsNotEmpty(warnings, result.Output);
		Assert.IsFalse(warnings.Any(line => line.Contains("TargetFramework=")), "The warning must come from the outer build, not once per target framework.");
	}

	[TestMethod]
	public void MultiTargetReferencesForOneTargetFrameworkAreChecked()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, """
			<PackageReference Include="Dapper" Version="2.0.4" CheckFor="patch" Condition="'$(TargetFramework)' == 'net8.0'" />
			<PackageReference Include="Polly" Version="7.0.0" CheckFor="none" Condition="'$(TargetFramework)' == 'net8.0'" />
			""", targetFramework: "net8.0;net10.0"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		Assert.AreEqual(1, CountListRuns(result.Output), result.Output);
		StringAssert.Contains(result.Output, "warning OUTDATED: Using package Dapper 2.0.4, Latest 2.0.");
		Assert.DoesNotContain("Using package Polly", result.Output);
	}

	[TestMethod]
	public void FailedCheckStaysAWarningUnderWarnAsError()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning + "<CheckPackageTimeout>1</CheckPackageTimeout><CheckPackageCacheHours>0</CheckPackageCacheHours>", """<PackageReference Include="Newtonsoft.Json" Version="13.0.1" />"""));
		repository.WriteFile("App/Library.cs", Projects.DocumentedClass);

		var result = repository.Dotnet("App", ["build", "-warnaserror"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning OUTDATED_CHECK_FAILED");
	}

	[TestMethod]
	public void PackageNotFoundAtTheSourcesIsNotReported()
	{
		// The test package exists only in a local folder source, so 'dotnet list package' cannot find a newest version.
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoGitVersioning, standardsCheckFor: ""));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build", "-v:n"]).AssertSuccess();

		Assert.AreEqual(1, CountListRuns(result.Output), result.Output);
		Assert.DoesNotContain("Using package ChartedCode.Sdk.Standards", result.Output);
	}

	private static int CountListRuns(string output) => Regex.Matches(output, "list package --outdated --no-restore").Count;
}
