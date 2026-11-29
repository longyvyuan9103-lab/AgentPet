using SessionPaws.App.Services;

namespace SessionPaws.App.Tests;

public sealed class SnapshotSequenceStateTests
{
    [Fact]
    public void DisplaySequenceDoesNotRejectNewMonitorSnapshots()
    {
        var state = new SnapshotSequenceState();
        Assert.True(state.TryAcceptMonitorSequence(10));

        for (var index = 0; index < 50; index++)
        {
            _ = state.NextDisplaySequence();
        }

        Assert.True(state.TryAcceptMonitorSequence(11));
        Assert.False(state.TryAcceptMonitorSequence(11));
    }
}
