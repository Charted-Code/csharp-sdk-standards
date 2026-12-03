namespace ChartedCode.Sdk.Standards.Tests;

[TestClass]
public sealed class BuildPropsTests
{
	private const string Properties = Projects.NoOutdatedCheck + Projects.NoGitVersioning;

	[TestMethod]
	public void CopiesTheTemplateToTheGitRootWhenMissing()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("src/App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("src/App/Library.cs", Projects.EmptyClass);

		var first = repository.Dotnet("src/App", ["build", "-v:n"]).AssertSuccess();
		StringAssert.Contains(first.Output, "ChartedCode.Sdk.Standards: Created");
		Assert.AreEqual(File.ReadAllText(PackageFixture.TemplatePath), File.ReadAllText(repository.PathOf("Directory.Build.props")));

		// The copied settings apply from the next restore.
		repository.Dotnet("src/App", ["build"]).AssertSuccess();
		Assert.IsTrue(File.Exists(repository.PathOf("src/App/packages.lock.json")));
	}

	[TestMethod]
	public void ParallelFirstBuildCreatesTheTemplateOnce()
	{
		var repository = TestRepository.Create();
		repository.Dotnet(".", ["new", "sln", "--name", "All", "--format", "sln"]).AssertSuccess();
		for (var index = 1; index <= 4; index++)
		{
			repository.WriteFile($"src/App{index}/App{index}.csproj", Projects.Consumer(Properties));
			repository.WriteFile($"src/App{index}/Library.cs", Projects.DocumentedClass.Replace("Fixture", $"Fixture{index}"));
			repository.Dotnet(".", ["sln", "All.sln", "add", $"src/App{index}/App{index}.csproj"]).AssertSuccess();
		}

		// Projects build at the same time, so they try to create the file at the same time.
		var result = repository.Dotnet(".", ["build", "All.sln", "-m", "-warnaserror", "-v:n"]).AssertSuccess();

		Assert.AreEqual(2, result.Output.Split("ChartedCode.Sdk.Standards: Created").Length, result.Output);
		Assert.AreEqual(File.ReadAllText(PackageFixture.TemplatePath), File.ReadAllText(repository.PathOf("Directory.Build.props")));
	}

	[TestMethod]
	public void KeepsAnExistingFileAndWarnsWhenLockFilesAreOff()
	{
		const string existing = "<Project><PropertyGroup><Authors>Tests</Authors></PropertyGroup></Project>";
		var repository = TestRepository.Create();
		repository.WriteFile("Directory.Build.props", existing);
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning NO_LOCK_FILE");
		Assert.AreEqual(existing, File.ReadAllText(repository.PathOf("Directory.Build.props")));
	}

	[TestMethod]
	public void NoWarningWhenTheExistingFileEnablesLockFiles()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("Directory.Build.props", "<Project><PropertyGroup><RestorePackagesWithLockFile>true</RestorePackagesWithLockFile></PropertyGroup></Project>");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.DoesNotContain("NO_LOCK_FILE", result.Output);
	}

	[TestMethod]
	public void FloatingVersionUpdatesLocallyButStaysLockedInCi()
	{
		var feed = TestRepository.Create(initializeGit: false);
		feed.WriteFile("Floating/Floating.csproj", """
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>netstandard2.0</TargetFramework><PackageId>Fixture.Floating</PackageId></PropertyGroup>
			</Project>
			""");
		feed.WriteFile("Floating/Class.cs", Projects.EmptyClass);
		var feedSource = feed.PathOf("packages");
		feed.Dotnet("Floating", ["pack", "--output", feedSource, "-p:PackageVersion=1.0.0"]).AssertSuccess();

		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, """<PackageReference Include="Fixture.Floating" Version="1.*" />""", packageSource: feedSource + ";"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.Dotnet("App", ["build"]).AssertSuccess();
		repository.Dotnet("App", ["build"]).AssertSuccess();
		var lockFile = repository.PathOf("App/packages.lock.json");
		StringAssert.Contains(File.ReadAllText(lockFile), "\"resolved\": \"1.0.0\"");

		feed.Dotnet("Floating", ["pack", "--output", feedSource, "-p:PackageVersion=1.1.0"]).AssertSuccess();

		repository.Dotnet("App", ["build"], new Dictionary<string, string> { ["CI"] = "true" }).AssertSuccess();
		StringAssert.Contains(File.ReadAllText(lockFile), "\"resolved\": \"1.0.0\"", "CI must use the locked version.");

		repository.Dotnet("App", ["build"]).AssertSuccess();
		StringAssert.Contains(File.ReadAllText(lockFile), "\"resolved\": \"1.1.0\"", "A local build must pick up the newest floating version.");
	}

	[TestMethod]
	public void MultiTargetProjectWarnsOnceFromTheOuterBuild()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("Directory.Build.props", "<Project><PropertyGroup><Authors>Tests</Authors></PropertyGroup></Project>");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, targetFramework: "net8.0;net10.0"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		var warnings = result.Output.Split('\n').Where(line => line.Contains("warning NO_LOCK_FILE")).ToList();
		Assert.IsNotEmpty(warnings, result.Output);
		Assert.IsFalse(warnings.Any(line => line.Contains("TargetFramework=")), "The warning must come from the outer build, not once per target framework.");
	}

	[TestMethod]
	public void MultiTargetProjectCopiesTheTemplate()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, targetFramework: "net8.0;net10.0"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.IsTrue(File.Exists(repository.PathOf("Directory.Build.props")), result.Output);
	}

	[TestMethod]
	public void UpgradeWarningsStayWarningsUnderWarnAsError()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("Directory.Build.props", "<Project><PropertyGroup><Authors>Tests</Authors></PropertyGroup></Project>");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoGitVersioning, """<PackageReference Include="Newtonsoft.Json" Version="13.0.1" />"""));
		repository.WriteFile("App/Library.cs", Projects.DocumentedClass);

		var result = repository.Dotnet("App", ["build", "-warnaserror"]).AssertSuccess();
		StringAssert.Contains(result.Output, "warning NO_LOCK_FILE");
		StringAssert.Contains(result.Output, "warning OUTDATED");

		var optIn = repository.Dotnet("App", ["build", "-warnaserror:OUTDATED"]);
		Assert.AreNotEqual(0, optIn.ExitCode, "An explicit opt-in must still make OUTDATED an error.");
		StringAssert.Contains(optIn.Output, "error OUTDATED");
	}
}
