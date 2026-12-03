using System.Runtime.Versioning;

namespace ChartedCode.Sdk.Standards.Tests;

[TestClass]
public sealed class GitVersioningTests
{
	private static TestRepository CreateRepository(string properties = "")
	{
		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoOutdatedCheck + properties));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.Commit();
		return repository;
	}

	[TestMethod]
	public void TaggedCommitUsesTheTag()
	{
		var repository = CreateRepository();
		repository.Tag("v1.2.0");

		Assert.AreEqual("1.2.0", repository.GetVersion("App"));
	}

	[TestMethod]
	public void UntaggedCommitAppendsTheShortHash()
	{
		var repository = CreateRepository();
		repository.Tag("1.2.0");
		repository.Commit("untagged");

		Assert.AreEqual($"1.2.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	[DataRow("deployed-prod")]
	[DataRow("2024-release")]
	[DataRow("20231201")]
	public void TagsThatAreNotVersionsAreIgnored(string tag)
	{
		var repository = CreateRepository();
		repository.Tag("1.2.0");
		repository.Commit("deployed");
		repository.Tag(tag);

		Assert.AreEqual($"1.2.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	public void CIBuildWithoutGitFails()
	{
		var repository = TestRepository.Create(initializeGit: false);
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoOutdatedCheck));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		var result = repository.Dotnet("App", ["build"], new Dictionary<string, string> { ["CI"] = "true" });

		Assert.AreNotEqual(0, result.ExitCode, result.Output);
		StringAssert.Contains(result.Output, "error GIT_VERSION_FAILED");
	}

	[TestMethod]
	public void ShallowCloneExplainsTheMissingVersion()
	{
		var origin = CreateRepository();
		origin.Tag("1.2.0");
		origin.Commit("untagged");
		var clone = TestRepository.Create(initializeGit: false);
		clone.Git("clone", "--quiet", "--depth", "1", new Uri(origin.Root).AbsoluteUri, ".");

		var result = clone.Dotnet("App", ["build"]).AssertSuccess();

		StringAssert.Contains(result.Output, "shallow clone");
		Assert.AreEqual($"0.0.0-x{clone.ShortHead()}", clone.GetVersion("App"));
	}

	[TestMethod]
	public void TagPrefixSelectsAndRemovesThePrefix()
	{
		var repository = CreateRepository("<StandardsGitTagPrefix>app-</StandardsGitTagPrefix>");
		repository.Tag("app-2.0.0");
		repository.Commit("other");
		repository.Tag("other-9.0.0");
		repository.Commit("untagged");

		Assert.AreEqual($"2.0.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	public void RepositoryWithoutTagsUsesZeroVersion()
	{
		var repository = CreateRepository();

		Assert.AreEqual($"0.0.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	public void FolderWithoutGitUsesZeroVersion()
	{
		var repository = TestRepository.Create(initializeGit: false);
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + Projects.NoOutdatedCheck));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);

		Assert.AreEqual("0.0.0", repository.GetVersion("App"));
	}

	[TestMethod]
	public void VersionFollowsNewCommitsAndTags()
	{
		var repository = CreateRepository();
		repository.Tag("1.0.0");
		Assert.AreEqual("1.0.0", repository.GetVersion("App"));

		repository.Commit("next");
		Assert.AreEqual($"1.0.0-x{repository.ShortHead()}", repository.GetVersion("App"));

		repository.Tag("1.1.0");
		Assert.AreEqual("1.1.0", repository.GetVersion("App"));
	}

	[TestMethod]
	public void NewTagOnAnOlderCommitIsUsed()
	{
		var repository = CreateRepository();
		repository.Tag("1.0.0");
		repository.Commit("second");
		var second = repository.Git("rev-parse", "HEAD").Output.Split('\n', 2)[1].Trim();
		repository.Commit("third");
		Assert.AreEqual($"1.0.0-x{repository.ShortHead()}", repository.GetVersion("App"));

		repository.Git("tag", "1.1.0", second);

		Assert.AreEqual($"1.1.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	public void ShortHashAsLongAsTheFullHashStillAddsTheSuffix()
	{
		var repository = CreateRepository();
		repository.Tag("1.0.0");
		repository.Commit("untagged");
		repository.Git("config", "core.abbrev", "40");

		Assert.AreEqual($"1.0.0-x{repository.ShortHead()}", repository.GetVersion("App"));
		Assert.AreEqual(40, repository.ShortHead().Length);
	}

	[TestMethod]
	public void OtherTagOnHeadDoesNotMakeItARelease()
	{
		var repository = CreateRepository("<StandardsGitTagPrefix>app-</StandardsGitTagPrefix>");
		repository.Tag("app-1.3.0");
		repository.Commit("library release");
		repository.Tag("lib-2.0.0");

		Assert.AreEqual($"1.3.0-x{repository.ShortHead()}", repository.GetVersion("App"));
	}

	[TestMethod]
	public void ProjectThatIsNotPackableOrPublishableIsVersioned()
	{
		var repository = CreateRepository("<IsPackable>false</IsPackable><IsPublishable>false</IsPublishable>");
		repository.Tag("1.2.0");

		Assert.AreEqual("1.2.0", repository.GetVersion("App"));
	}

	[TestMethod]
	public void TimedOutGitCommandIsReported()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("The fake git is a shell script.");
			return;
		}

		var repository = CreateRepository();
		repository.Tag("1.0.0");
		var slowGit = FakeGit(repository, "case \"$*\" in *describe*) sleep 5;; esac");

		var result = repository.Dotnet("App", ["msbuild", "-restore", "-t:StandardsGitVersioning", "-p:StandardsGitTimeout=1000", "-v:n"], slowGit).AssertSuccess();

		StringAssert.Contains(result.Output, "A git command failed or timed out");
		Assert.AreEqual("1.0.0", repository.GetVersion("App"));
	}

	[TestMethod]
	public void TimedOutGitCommandFailsTheBuildInCI()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("The fake git is a shell script.");
			return;
		}

		var repository = CreateRepository();
		repository.Tag("1.0.0");
		var slowGit = FakeGit(repository, "case \"$*\" in *describe*) sleep 5;; esac");
		slowGit["CI"] = "true";

		var result = repository.Dotnet("App", ["msbuild", "-restore", "-t:StandardsGitVersioning", "-p:StandardsGitTimeout=1000"], slowGit);

		Assert.AreNotEqual(0, result.ExitCode, result.Output);
		StringAssert.Contains(result.Output, "error GIT_VERSION_FAILED");
	}

	[TestMethod]
	public void GitWarningLinesAreIgnored()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("The fake git is a shell script.");
			return;
		}

		var repository = CreateRepository();
		repository.Tag("1.0.0");
		repository.Commit("untagged");
		var noisyGit = FakeGit(repository, "case \"$*\" in *rev-parse*) echo 'warning: test warning' >&2;; esac");

		var version = repository.Dotnet("App", ["msbuild", "-restore", "-t:StandardsGitVersioning", "-getProperty:Version"], noisyGit).AssertSuccess();

		StringAssert.EndsWith(version.Output.Trim(), $"1.0.0-x{repository.ShortHead()}");
	}

	[TestMethod]
	public void OutdatedCheckDoesNotRunGitAgain()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("The fake git is a shell script.");
			return;
		}

		var repository = TestRepository.Create();
		repository.WriteFile("App/App.csproj", Projects.Consumer(Projects.NoBuildPropsCopy + "<CheckPackageCacheHours>0</CheckPackageCacheHours>", """<PackageReference Include="Newtonsoft.Json" Version="12.0.1" />"""));
		repository.WriteFile("App/Library.cs", Projects.EmptyClass);
		repository.Commit();
		repository.Tag("1.0.0");
		var log = repository.PathOf("git-calls.log");
		var loggingGit = FakeGit(repository, $"echo \"$*\" >> '{log}'");
		repository.Dotnet("App", ["build"]).AssertSuccess();

		File.Delete(log);
		repository.Dotnet("App", ["build", "-p:CheckPackageVersions=false"], loggingGit).AssertSuccess();
		var withoutCheck = File.ReadAllLines(log).Length;
		File.Delete(log);
		var result = repository.Dotnet("App", ["build", "-v:n"], loggingGit).AssertSuccess();
		var withCheck = File.ReadAllLines(log).Length;

		StringAssert.Contains(result.Output, " list package --outdated");
		Assert.AreEqual(withoutCheck, withCheck, "The outdated check must not add git calls.");
	}

	/// <summary>Puts a 'git' script first on the PATH. The script runs <paramref name="before"/>, then the real git.</summary>
	[UnsupportedOSPlatform("windows")]
	private static Dictionary<string, string> FakeGit(TestRepository repository, string before)
	{
		var path = Environment.GetEnvironmentVariable("PATH")!;
		var realGit = path.Split(Path.PathSeparator).Select(directory => Path.Combine(directory, "git")).First(File.Exists);
		var directory = repository.PathOf("fake-git");
		repository.WriteFile("fake-git/git", $"#!/bin/sh\n{before}\nexec \"{realGit}\" \"$@\"\n");
		File.SetUnixFileMode(Path.Combine(directory, "git"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		return new Dictionary<string, string> { ["PATH"] = directory + Path.PathSeparator + path };
	}
}
