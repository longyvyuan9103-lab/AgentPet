using SessionPaws.App.Services;

namespace SessionPaws.App.Tests;

public sealed class AgentLogMonitorOptionsTests
{
    [Fact]
    public void CreateDefault_PreservesTheLegacyStatePathOverride()
    {
        const string currentVariable = "SESSIONPAWS_STATE_PATH";
        const string legacyVariable = "AGENTPET_STATE_PATH";
        var previousCurrent = Environment.GetEnvironmentVariable(currentVariable);
        var previousLegacy = Environment.GetEnvironmentVariable(legacyVariable);
        try
        {
            Environment.SetEnvironmentVariable(currentVariable, null);
            Environment.SetEnvironmentVariable(
                legacyVariable,
                @"C:\synthetic\legacy-monitor-state.json");

            var options = AgentLogMonitorOptions.CreateDefault();

            Assert.Equal(
                @"C:\synthetic\legacy-monitor-state.json",
                options.StatePath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(currentVariable, previousCurrent);
            Environment.SetEnvironmentVariable(legacyVariable, previousLegacy);
        }
    }

    [Fact]
    public void CreateDefault_PrefersTheCurrentStatePathOverride()
    {
        const string currentVariable = "SESSIONPAWS_STATE_PATH";
        const string legacyVariable = "AGENTPET_STATE_PATH";
        var previousCurrent = Environment.GetEnvironmentVariable(currentVariable);
        var previousLegacy = Environment.GetEnvironmentVariable(legacyVariable);
        try
        {
            Environment.SetEnvironmentVariable(
                currentVariable,
                @"C:\synthetic\current-monitor-state.json");
            Environment.SetEnvironmentVariable(
                legacyVariable,
                @"C:\synthetic\legacy-monitor-state.json");

            var options = AgentLogMonitorOptions.CreateDefault();

            Assert.Equal(
                @"C:\synthetic\current-monitor-state.json",
                options.StatePath);
        }
        finally
        {
            Environment.SetEnvironmentVariable(currentVariable, previousCurrent);
            Environment.SetEnvironmentVariable(legacyVariable, previousLegacy);
        }
    }
}
