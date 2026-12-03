namespace ChartedCode.Sdk.Standards.Tests;

/// <summary>Packs ChartedCode.Sdk.Standards once per test run into a temporary package source.</summary>
[TestClass]
public static class PackageFixture
{
	public const string PackageVersion = "99.0.0-test";

	public static string RepositoryRoot { get; } = FindRepositoryRoot();

	public static string TemplatePath { get; } = Path.Combine(RepositoryRoot, "src", "ChartedCode.Sdk.Standards", "props", "Directory.Build.props");

	/// <summary>Parent folder of every test repository. It contains a copy of global.json, so tests use the same SDK as the repository.</summary>
	public static string RunDirectory { get; private set; } = "";

	public static string PackageSource => Path.Combine(RunDirectory, "packages");

	/// <summary>A global packages folder for this run only, so a new pack is never hidden by an older copy with the same version.</summary>
	public static string PackagesPath => Path.Combine(RunDirectory, "nuget-cache");

	[AssemblyInitialize]
	public static void Pack(TestContext context)
	{
		RunDirectory = Path.Combine(Path.GetTempPath(), "chartedcode-sdk-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(PackageSource);
		File.Copy(Path.Combine(RepositoryRoot, "global.json"), Path.Combine(RunDirectory, "global.json"));

		var project = Path.Combine(RepositoryRoot, "src", "ChartedCode.Sdk.Standards", "ChartedCode.Sdk.Standards.csproj");
		Command.Run(RunDirectory, "dotnet",
		[
			"pack", project,
			"--output", PackageSource,
			"-p:UseStandardsGitVersioning=false",
			"-p:CheckPackageVersions=false",
			$"-p:PackageVersion={PackageVersion}",
		]).AssertSuccess();
	}

	[AssemblyCleanup]
	public static void Cleanup()
	{
		try
		{
			// Git makes its object files read-only, and Windows does not delete read-only files.
			foreach (var file in Directory.EnumerateFiles(RunDirectory, "*", SearchOption.AllDirectories))
			{
				File.SetAttributes(file, FileAttributes.Normal);
			}

			Directory.Delete(RunDirectory, recursive: true);
		}
		catch (IOException)
		{
			// Leave the folder for inspection when a process still holds a file.
		}
	}

	private static string FindRepositoryRoot()
	{
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Combine(directory.FullName, "ChartedCode.Sdk.Standards.sln")))
			{
				return directory.FullName;
			}
		}

		throw new InvalidOperationException($"Cannot find ChartedCode.Sdk.Standards.sln above {AppContext.BaseDirectory}.");
	}
}
