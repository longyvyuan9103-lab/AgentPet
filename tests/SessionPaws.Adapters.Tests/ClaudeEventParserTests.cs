using SessionPaws.Adapters.Claude;
using SessionPaws.Core;
using System.Text.Json;

namespace SessionPaws.Adapters.Tests;

public sealed class ClaudeEventParserTests
{
    [Theory]
    [InlineData("[]")]
    [InlineData("123")]
    [InlineData("\"x\"")]
    [InlineData("null")]
    public void ParseLine_NonObjectJson_ReturnsNull(string line)
    {
        var parser = new ClaudeEventParser("session-1");

        var result = parser.ParseLine(
            line,
            DateTimeOffset.Parse("2026-11-24T12:00:00+08:00"));

        Assert.Null(result);
    }

    [Fact]
    public void ParseLine_ExtractsModelAndClaudeUsage()
    {
        var parser = new ClaudeEventParser("session-1");
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        var agentEvent = parser.ParseLine(
            """{"type":"assistant","uuid":"outer-1","message":{"id":"message-1","model":"claude-sonnet-5-5","usage":{"input_tokens":2,"cache_creation_input_tokens":100,"cache_read_input_tokens":50,"output_tokens":20}}}""",
            timestamp);

        Assert.NotNull(agentEvent);
        Assert.Equal(AgentKind.ClaudeCode, agentEvent.Agent);
        Assert.Equal("session-1", agentEvent.SessionId);
        Assert.Equal("claude-sonnet-5-5", agentEvent.Model);
        Assert.Equal(172, agentEvent.Usage.TotalTokens);
        Assert.Equal("claude:message-1", agentEvent.DedupeKey);
    }

    [Fact]
    public void ParseLine_ToolResult_IsWorkingWithoutStoringContent()
    {
        var parser = new ClaudeEventParser("session-1");
        var agentEvent = parser.ParseLine(
            """{"type":"user","uuid":"outer-2","message":{"content":[{"type":"tool_result","content":"private sentinel"}]}}""",
            DateTimeOffset.Parse("2026-11-24T12:00:00+08:00"));

        Assert.NotNull(agentEvent);
        Assert.Equal(ActivityKind.Working, agentEvent.Activity);
        Assert.DoesNotContain("private sentinel", agentEvent.ToString());
    }

    [Fact]
    public void ParseLine_DuplicateMessageId_UsesSameDedupeKey()
    {
        var parser = new ClaudeEventParser("session-1");
        var timestamp = DateTimeOffset.Parse("2026-11-24T12:00:00+08:00");
        const string line =
            """{"type":"assistant","uuid":"u1","message":{"id":"message-1","model":"claude-sonnet-5-5","usage":{"input_tokens":2,"cache_creation_input_tokens":10,"cache_read_input_tokens":20,"output_tokens":30}}}""";

        var first = parser.ParseLine(line, timestamp);
        var second = parser.ParseLine(line, timestamp);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first.DedupeKey, second.DedupeKey);
    }

    [Fact]
    public void ParseLine_BoundsModelAndSaturatesTokenTotal()
    {
        var parser = new ClaudeEventParser();
        var longModel = new string('m', AgentMetadata.MaxModelLength + 50);
        var result = parser.ParseLine(
            JsonSerializer.Serialize(new
            {
                type = "assistant",
                sessionId = new string('s', AgentMetadata.MaxSessionIdLength + 50),
                message = new
                {
                    id = "message-1",
                    model = longModel,
                    usage = new
                    {
                        input_tokens = long.MaxValue,
                        cache_creation_input_tokens = long.MaxValue,
                        cache_read_input_tokens = -10,
                        output_tokens = long.MaxValue,
                    },
                },
            }),
            DateTimeOffset.Parse("2026-11-24T12:00:00+08:00"));

        Assert.NotNull(result);
        Assert.Equal(AgentMetadata.MaxSessionIdLength, result.SessionId.Length);
        Assert.Equal(AgentMetadata.MaxModelLength, result.Model!.Length);
        Assert.Equal(AgentMetadata.MaxTokenValue, result.Usage.TotalTokens);
        Assert.Equal(0, result.Usage.CachedInputTokens);
        Assert.True(result.Usage.IsValid);
    }
}
