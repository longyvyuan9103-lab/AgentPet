using SessionPaws.Diagnostics;

namespace SessionPaws.App.Tests;

public sealed class DiagnosticsRunnerTests
{
    [Fact]
    public async Task RunAsync_DoesNotLeakPathsAndCleansGeneratedState()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"sessionpaws-diagnostics-test-{Guid.NewGuid():N}");
        var codexPath = Path.Combine(directory, "codex-canary-user");
        var claudePath = Path.Combine(directory, "claude-canary-user");
        var stateRoot = Path.Combine(directory, "state-root");
        Directory.CreateDirectory(codexPath);
        Directory.CreateDirectory(claudePath);
        try
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            var exitCode = await DiagnosticsRunner.RunAsync(
                [codexPath, claudePath],
                stdout,
                stderr,
                stateRoot);

            var output = stdout.ToString();
            Assert.Equal(0, exitCode);
            Assert.Equal(string.Empty, stderr.ToString());
            Assert.DoesNotContain(directory, output);
            Assert.DoesNotContain("canary-user", output);
            Assert.Contains("\"CodexSessionsAvailable\":true", output);
            Assert.Contains("\"ClaudeProjectsAvailable\":true", output);
            Assert.Contains("\"StateStorage\":\"temporary\"", output);
            Assert.False(Directory.Exists(stateRoot));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RunAsync_PreservesExplicitStatePath()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"sessionpaws-diagnostics-test-{Guid.NewGuid():N}");
        var codexPath = Path.Combine(directory, "codex");
        var claudePath = Path.Combine(directory, "claude");
        var statePath = Path.Combine(directory, "explicit-state.json");
        Directory.CreateDirectory(codexPath);
        Directory.CreateDirectory(claudePath);
        try
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            var exitCode = await DiagnosticsRunner.RunAsync(
                [codexPath, claudePath, statePath],
                stdout,
                stderr,
                Path.Combine(directory, "unused-state-root"));

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(statePath));
            Assert.Contains(
                "\"StateStorage\":\"explicit\"",
                stdout.ToString());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void DescribeFailure_DoesNotIncludeExceptionMessage()
    {
        var canary = "C:" + "\\Users" + "\\canary-user\\private";

        var message = DiagnosticsRunner.DescribeFailure(
            new IOException(canary));

        Assert.DoesNotContain(canary, message);
        Assert.Contains("IOException", message);
    }
}
