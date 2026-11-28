using AgentPet.Adapters.Codex;
using AgentPet.Core;

namespace AgentPet.Adapters.Tests;

public sealed class CodexEventParserTests
{
    [Theory]
    [InlineData("[]")]
    [InlineData("123")]
    [InlineData("\"x\"")]
    [InlineData("null")]
    public void ParseLine_NonObjectJson_ReturnsNull(string line)
    {
        var parser = new CodexEventParser();

        var result = parser.ParseLine(
            line,
            DateTimeOffset.Parse("2026-11-24T12:00:00+08:00"));

        Assert.Null(result);
    }

    [Fact]
    public void ParseLine_ExtractsModelProviderAndDeduplicatedUsage()
    {
        var parser = new CodexEventParser();
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");

        parser.ParseLine(
            """{"type":"session_meta","payload":{"id":"session-1","model_provider":"custom"}}""",
            timestamp);
        parser.ParseLine(
            """{"type":"turn_context","payload":{"turn_id":"turn-1","model":"deepseek-flash"}}""",
            timestamp);
        var agentEvent = parser.ParseLine(
            """{"type":"token_usage_record","payload":{"session_id":"session-1","turn_id":"turn-1","response_id":"response-1","usage":{"input_tokens":100,"cached_input_tokens":50,"cache_write_input_tokens":0,"output_tokens":20,"reasoning_output_tokens":5,"total_tokens":120}}}""",
            timestamp);

        Assert.NotNull(agentEvent);
        Assert.Equal(AgentKind.Codex, agentEvent.Agent);
        Assert.Equal("session-1", agentEvent.SessionId);
        Assert.Equal("deepseek-flash", agentEvent.Model);
        Assert.Equal("custom", agentEvent.Provider);
        Assert.Equal(120, agentEvent.Usage.TotalTokens);
        Assert.Equal("codex:response-1", agentEvent.DedupeKey);
    }

    [Fact]
    public void Parser_IgnoresEventMsgTokenCount_WhenRecordPresent()
    {
        var parser = new CodexEventParser();
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");

        var eventMessage = parser.ParseLine(
            """{"type":"event_msg","payload":{"type":"token_count","info":{"last_token_usage":{"total_tokens":120},"total_token_usage":{"total_tokens":120}}}}""",
            timestamp);
        var record = parser.ParseLine(
            """{"type":"token_usage_record","payload":{"session_id":"session-1","turn_id":"turn-1","response_id":"response-1","usage":{"input_tokens":100,"cached_input_tokens":50,"cache_write_input_tokens":0,"output_tokens":20,"reasoning_output_tokens":5,"total_tokens":120}}}""",
            timestamp);

        Assert.Null(eventMessage);
        Assert.NotNull(record);
        Assert.Equal(120, record.Usage.TotalTokens);
    }
}