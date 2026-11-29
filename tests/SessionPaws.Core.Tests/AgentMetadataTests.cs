using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class AgentMetadataTests
{
    [Fact]
    public void NormalizeLabel_RemovesControlAndFormatCharactersAndCapsLength()
    {
        var input = "  alpha\u0001\u202E" + new string('x', 200);

        var result = AgentMetadata.NormalizeLabel(
            input,
            "unknown",
            AgentMetadata.MaxModelLength);

        Assert.StartsWith("alphax", result, StringComparison.Ordinal);
        Assert.True(result.Length <= AgentMetadata.MaxModelLength);
        Assert.DoesNotContain('\u0001', result);
        Assert.DoesNotContain('\u202E', result);
    }

    [Fact]
    public void NormalizeLabel_DoesNotSplitSupplementalRune()
    {
        var input = new string('a', AgentMetadata.MaxModelLength - 1) + "😀";

        var result = AgentMetadata.NormalizeLabel(
            input,
            "unknown",
            AgentMetadata.MaxModelLength);

        Assert.Equal(AgentMetadata.MaxModelLength - 1, result.Length);
        Assert.DoesNotContain(result, char.IsSurrogate);
    }

    [Fact]
    public void TokenUsage_SanitizesNegativeValuesAndSaturatesAddition()
    {
        var invalid = new TokenUsage(-1, 2, 3, 4, 5, 6);
        Assert.False(invalid.IsValid);
        Assert.Equal(TokenUsage.Zero.InputTokens, invalid.Sanitize().InputTokens);

        var saturated = new TokenUsage(
            long.MaxValue,
            0,
            0,
            0,
            0,
            long.MaxValue).Add(
                new TokenUsage(1, 0, 0, 1, 0, 1));
        Assert.Equal(long.MaxValue, saturated.InputTokens);
        Assert.Equal(long.MaxValue, saturated.TotalTokens);
    }

    [Fact]
    public void ComputeTotal_IsBoundedAndNonNegative()
    {
        Assert.Equal(
            AgentMetadata.MaxTokenValue,
            TokenUsage.ComputeTotal(
                long.MaxValue,
                long.MaxValue,
                -10));
    }
}
