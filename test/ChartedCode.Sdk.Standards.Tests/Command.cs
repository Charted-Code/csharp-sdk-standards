using System.Diagnostics;

namespace ChartedCode.Sdk.Standards.Tests;

internal sealed record CommandResult(int ExitCode, string Output)
{
	public CommandResult AssertSuccess()
	{
		Assert.AreEqual(0, ExitCode, Output);
		return this;
	}
}

internal static class Command
{
	private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

	// Variables that the 'dotnet test' host passes down and that would point a child build at the wrong SDK or a shared build node.
	private static readonly string[] RemovedVariables =
	[
		"CI",
		"TF_BUILD",
		"GITHUB_ACTIONS",
		"APPVEYOR",
		"TRAVIS",
		"CIRCLECI",
		"CODEBUILD_BUILD_ID",
		"BUILD_ID",
		"TEAMCITY_VERSION",
		"JB_SPACE_API_URL",
		"MSBuildExtensionsPath",
		"MSBuildSDKsPath",
		"MSBUILD_EXE_PATH",
		"MSBuildLoadMicrosoftTargetsReadOnly",
	];

	public static CommandResult Run(string workingDirectory, string fileName, IEnumerable<string> arguments, IReadOnlyDictionary<string, string>? environment = null)
	{
		var startInfo = new ProcessStartInfo(fileName)
		{
			WorkingDirectory = workingDirectory,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		foreach (var name in RemovedVariables)
		{
			startInfo.Environment.Remove(name);
		}

		// No build node reuse, so every build reads the package files from disk.
		startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
		startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
		startInfo.Environment["DOTNET_NOLOGO"] = "1";
		startInfo.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
		if (environment is not null)
		{
			foreach (var (name, value) in environment)
			{
				startInfo.Environment[name] = value;
			}
		}

		using var process = new Process { StartInfo = startInfo };
		var output = new System.Text.StringBuilder();
		process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
		process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
		process.Start();
		process.BeginOutputReadLine();
		process.BeginErrorReadLine();
		if (!process.WaitForExit(Timeout))
		{
			process.Kill(entireProcessTree: true);
			Assert.Fail($"'{fileName} {string.Join(' ', arguments)}' did not finish within {Timeout}.{Environment.NewLine}{output}");
		}

		process.WaitForExit();
		return new CommandResult(process.ExitCode, $"> {fileName} {string.Join(' ', arguments)}{Environment.NewLine}{output}");
	}
}
