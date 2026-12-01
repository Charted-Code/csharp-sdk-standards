namespace ChartedCode.Sdk.Standards.Tests;

/// <summary>A temporary folder with a git repository, used to build one consumer project.</summary>
internal sealed class TestRepository
{
	private TestRepository(string root)
	{
		Root = root;
	}

	public string Root { get; }

	public static TestRepository Create(bool initializeGit = true)
	{
		var root = Path.Combine(PackageFixture.RunDirectory, Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		var repository = new TestRepository(root);
		if (initializeGit)
		{
			repository.Git("init", "--quiet");
			repository.Git("config", "user.email", "tests@example.com");
			repository.Git("config", "user.name", "Tests");
			repository.Git("config", "commit.gpgsign", "false");
			repository.Git("config", "tag.gpgsign", "false");
			repository.Git("config", "core.hooksPath", ".git/no-hooks");
			repository.WriteFile(".gitignore", "bin/\nobj/\n");
		}

		return repository;
	}

	public string PathOf(string relativePath) => Path.Combine(Root, relativePath);

	public void WriteFile(string relativePath, string content)
	{
		var path = PathOf(relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}

	public void Commit(string message = "commit")
	{
		Git("add", "--all");
		Git("commit", "--quiet", "--allow-empty", "--message", message);
	}

	public void Tag(string name) => Git("tag", name);

	public string ShortHead() => Git("rev-parse", "--short", "HEAD").Output.Split('\n', 2)[1].Trim();

	public CommandResult Git(params string[] arguments) => Command.Run(Root, "git", arguments).AssertSuccess();

	public CommandResult Dotnet(string relativeDirectory, IEnumerable<string> arguments, IReadOnlyDictionary<string, string>? environment = null) =>
		Command.Run(PathOf(relativeDirectory), "dotnet", arguments, environment);

	/// <summary>Restores, runs only the git versioning target, and returns the resulting Version.</summary>
	public string GetVersion(string relativeDirectory, params string[] extraArguments)
	{
		var result = Dotnet(relativeDirectory, ["msbuild", "-restore", "-t:StandardsGitVersioning", "-getProperty:Version", .. extraArguments]).AssertSuccess();
		return result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Last();
	}
}
