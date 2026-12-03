using System.IO.Compression;
using System.Text.Json;
using System.Reflection.PortableExecutable;

namespace ChartedCode.Sdk.Standards.Tests;

[TestClass]
public sealed class PackagingTests
{
	private const string Properties = Projects.NoOutdatedCheck + Projects.NoGitVersioning + Projects.NoBuildPropsCopy + "<PackageVersion>1.0.0</PackageVersion>";

	private const string SymbolPackage = "<IncludeSymbols>true</IncludeSymbols><SymbolPackageFormat>snupkg</SymbolPackageFormat>";

	[TestMethod]
	public void PackEmbedsThePdbInTheAssembly()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		CollectionAssert.DoesNotContain(Entries(repository.PathOf("App/out/App.1.0.0.nupkg")), "lib/net10.0/App.pdb");
		using var stream = File.OpenRead(repository.PathOf("App/bin/Release/net10.0/App.dll"));
		using var reader = new PEReader(stream);
		Assert.IsTrue(reader.ReadDebugDirectory().Any(entry => entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb), "The assembly must contain an embedded PDB.");
	}

	[TestMethod]
	public void PackIncludesTheDocumentationFile()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		CollectionAssert.Contains(Entries(repository.PathOf("App/out/App.1.0.0.nupkg")), "lib/net10.0/App.xml");
		StringAssert.Contains(result.Output, "warning CS1591");
	}

	[TestMethod]
	[DataRow("", """<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.0.1" />""", DisplayName = "Microsoft.NET.Test.Sdk")]
	[DataRow("<IsTestProject>true</IsTestProject>", "", DisplayName = "IsTestProject set after the package props")]
	public void TestProjectsDoNotBuildTheDocumentationFile(string properties, string items)
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties + properties, items));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.IsFalse(File.Exists(repository.PathOf("App/bin/Debug/net10.0/App.xml")));
		Assert.DoesNotContain("CS1591", result.Output);
	}

	[TestMethod]
	public void PackValidatesTheApiOfEachTargetFramework()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, targetFramework: "netstandard2.0;net10.0"));
		repository.WriteFile("App/Library.cs", "namespace Fixture { /// <summary>Library.</summary>\npublic class Library {\n#if NETSTANDARD2_0\n/// <summary>Only in netstandard2.0.</summary>\npublic void Extra() { }\n#endif\n} }\n");

		var result = repository.Dotnet("App", ["pack", "--output", "out"]);

		Assert.AreNotEqual(0, result.ExitCode, result.Output);
		StringAssert.Contains(result.Output, "CP0002");
	}

	[TestMethod]
	public void BuildCopiesThePdbOfAPackage()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("SymbolsLibrary/SymbolsLibrary.csproj", Projects.Consumer(Properties + "<DebugType>portable</DebugType>"));
		repository.WriteFile("SymbolsLibrary/Library.cs", Projects.EmptyClass);
		repository.Dotnet("SymbolsLibrary", ["pack", "--output", "out"]).AssertSuccess();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties, """<PackageReference Include="SymbolsLibrary" Version="1.0.0" />""", packageSource: repository.PathOf("SymbolsLibrary/out") + ";"));
		repository.WriteFile("App/Consumer.cs", "namespace Consumer { public class Thing { } }\n");

		repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.IsTrue(File.Exists(repository.PathOf("App/bin/Debug/net10.0/SymbolsLibrary.pdb")));
	}

	[TestMethod]
	public void ApplicationsKeepTheDocumentationFileWithoutCS1591()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties + "<OutputType>Exe</OutputType>"));
		repository.WriteFile("App/Program.cs", "System.Console.WriteLine();\nnamespace Fixture { public class Controller { public void Get() { } } }\n");

		var result = repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.IsTrue(File.Exists(repository.PathOf("App/bin/Debug/net10.0/App.xml")));
		Assert.DoesNotContain("CS1591", result.Output);
	}

	[TestMethod]
	public void PackWithoutARepositoryUrlWarns()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.Commit();

		var result = repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		StringAssert.Contains(result.Output, "warning PACKAGE_METADATA");
	}

	[TestMethod]
	public void PackGetsTheRepositoryUrlFromTheGitRemote()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.Commit();
		repository.Git("remote", "add", "origin", "https://github.com/example/repository.git");

		var result = repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		Assert.DoesNotContain("PACKAGE_METADATA", result.Output);
	}

	[TestMethod]
	[DataRow("TF_BUILD=True", "true", DisplayName = "Azure Pipelines")]
	[DataRow("GITHUB_ACTIONS=true", "true", DisplayName = "GitHub Actions")]
	[DataRow("BUILD_ID=7;BUILD_URL=https://jenkins.example/job/7/", "true", DisplayName = "Jenkins")]
	[DataRow("CI=false;TF_BUILD=True", "", DisplayName = "CI=false turns detection off")]
	[DataRow("", "", DisplayName = "Local build")]
	public void CISystemsAreDetected(string variables, string expected)
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		var environment = variables.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(variable => variable.Split('=', 2)).ToDictionary(parts => parts[0], parts => parts[1]);

		var result = repository.Dotnet("App", ["msbuild", "-restore", "-t:StandardsGitVersioning", "-getProperty:ContinuousIntegrationBuild", "-getProperty:CIEnv"], environment).AssertSuccess();

		// With more than one property, MSBuild writes them as JSON after the restore output.
		using var json = JsonDocument.Parse(result.Output[result.Output.IndexOf('{')..]);
		Assert.AreEqual(expected, json.RootElement.GetProperty("Properties").GetProperty("ContinuousIntegrationBuild").GetString());
	}

	[TestMethod]
	public void SymbolPackageWithTheEmbeddedDefaultExplainsTheFix()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties + SymbolPackage));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["pack", "--output", "out"]);

		Assert.AreNotEqual(0, result.ExitCode, result.Output);
		StringAssert.Contains(result.Output, "error EMBEDDED_PDB_SNUPKG");
		Assert.DoesNotContain("NU5017", result.Output);
	}

	[TestMethod]
	public void PackIncludesThePdbWithPortableDebugType()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties + "<DebugType>portable</DebugType>"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		CollectionAssert.Contains(Entries(repository.PathOf("App/out/App.1.0.0.nupkg")), "lib/net10.0/App.pdb");
	}

	[TestMethod]
	public void SymbolPackageWorksWithPortableDebugType()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties + SymbolPackage + "<DebugType>portable</DebugType>"));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		repository.Dotnet("App", ["pack", "--output", "out"]).AssertSuccess();

		CollectionAssert.Contains(Entries(repository.PathOf("App/out/App.1.0.0.snupkg")), "lib/net10.0/App.pdb");
		CollectionAssert.DoesNotContain(Entries(repository.PathOf("App/out/App.1.0.0.nupkg")), "lib/net10.0/App.pdb");
	}

	[TestMethod]
	public void UseStandardsPackagingFalseKeepsTheSdkDefault()
	{
		var repository = TestRepository.Create();
		repository.WriteFile("Directory.Build.props", "<Project><PropertyGroup><UseStandardsPackaging>false</UseStandardsPackaging></PropertyGroup></Project>");
		repository.WriteFile("App/App.csproj", Projects.Consumer(Properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		repository.Dotnet("App", ["build"]).AssertSuccess();

		Assert.IsTrue(File.Exists(repository.PathOf("App/bin/Debug/net10.0/App.pdb")));
		Assert.IsFalse(File.Exists(repository.PathOf("App/bin/Debug/net10.0/App.xml")));
	}

	private static List<string> Entries(string packagePath)
	{
		using var package = ZipFile.OpenRead(packagePath);
		return package.Entries.Select(entry => entry.FullName).ToList();
	}
}
