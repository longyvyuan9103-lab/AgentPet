namespace SessionPaws.App.Services;

public sealed class SnapshotSequenceState
{
    private long _lastMonitorSequence = -1;
    private long _displaySequence;

    public bool TryAcceptMonitorSequence(long sequence)
    {
        if (sequence <= _lastMonitorSequence)
        {
            return false;
        }

        _lastMonitorSequence = sequence;
        return true;
    }

    public long NextDisplaySequence() => ++_displaySequence;
}
