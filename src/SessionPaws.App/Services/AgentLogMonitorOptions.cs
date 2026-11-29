using System.IO;

namespace SessionPaws.App.Services;

public sealed record AgentLogMonitorOptions(
    string CodexSessionsPath,
    string ClaudeProjectsPath,
    string? StatePath = null,
    TimeSpan? SessionIdleTimeout = null,
    TimeSpan? SoftIdleTimeout = null,
    DateOnly? DiscoveryStartDate = null)
{
    public static AgentLogMonitorOptions CreateDefault()
    {
        var codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
        var claudeConfigHome = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return new AgentLogMonitorOptions(
            Path.Combine(
                string.IsNullOrWhiteSpace(codexHome)
                    ? Path.Combine(userProfile, ".codex")
                    : codexHome,
                "sessions"),
            Path.Combine(
                string.IsNullOrWhiteSpace(claudeConfigHome)
                    ? Path.Combine(userProfile, ".claude")
                    : claudeConfigHome,
                "projects"),
            StatePath:
                Environment.GetEnvironmentVariable("SESSIONPAWS_STATE_PATH") ??
                Environment.GetEnvironmentVariable("AGENTPET_STATE_PATH"));
    }
}
