using System.Text;

namespace SessionPaws.Core;

public sealed record TailReadResult(
    IReadOnlyList<string> Lines,
    long NextOffset,
    int SkippedOversizedLines = 0);

public static class JsonlTailReader
{
    public static TailReadResult ReadNewLines(
        string path,
        long offset,
        int bufferSize = 64 * 1024,
        int maxLineBytes = 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        var lines = new List<string>();
        var result = VisitCompleteLines(
            path,
            offset,
            (line, _) => lines.Add(line),
            bufferSize,
            maxLineBytes,
            cancellationToken);
        return result with { Lines = lines };
    }

    public static TailReadResult VisitCompleteLines(
        string path,
        long offset,
        Action<string, long> onLine,
        int bufferSize = 64 * 1024,
        int maxLineBytes = 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(onLine);
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(path))
        {
            return new TailReadResult([], 0);
        }

        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        if (offset < 0 || offset > stream.Length)
        {
            offset = 0;
        }

        stream.Seek(offset, SeekOrigin.Begin);
        var buffer = new byte[Math.Max(1024, bufferSize)];
        using var lineBuffer = new MemoryStream();
        var absolutePosition = offset;
        var lastCompleteLineOffset = offset;
        var lineStartOffset = offset;
        var skippingLine = false;
        var skippedOversizedLines = 0;

        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var index = 0; index < read; index++)
            {
                var value = buffer[index];
                if (value == (byte)'\n')
                {
                    if (skippingLine)
                    {
                        skippedOversizedLines++;
                        skippingLine = false;
                        lineBuffer.SetLength(0);
                        lastCompleteLineOffset = absolutePosition + index + 1;
                        lineStartOffset = lastCompleteLineOffset;
                        continue;
                    }

                    EmitLine(lineBuffer, lineStartOffset, onLine);
                    lineBuffer.SetLength(0);
                    lastCompleteLineOffset = absolutePosition + index + 1;
                    lineStartOffset = lastCompleteLineOffset;
                    continue;
                }

                lineBuffer.WriteByte(value);
                if (lineBuffer.Length > maxLineBytes)
                {
                    skippingLine = true;
                    lineBuffer.SetLength(0);
                }
            }

            absolutePosition += read;
        }

        if (skippingLine)
        {
            // Keep the cursor at the oversized line's start. If the writer
            // later appends a newline, the next read can skip that whole line
            // instead of parsing its tail as a new JSON fragment.
            lastCompleteLineOffset = lineStartOffset;
        }

        return new TailReadResult([], lastCompleteLineOffset, skippedOversizedLines);
    }

    private static void EmitLine(
        MemoryStream lineBuffer,
        long lineOffset,
        Action<string, long> onLine)
    {
        var lineBytes = lineBuffer.ToArray();
        var lineLength = lineBytes.Length;
        if (lineLength > 0 && lineBytes[^1] == (byte)'\r')
        {
            lineLength--;
        }

        if (lineLength == 0)
        {
            return;
        }

        var line = Encoding.UTF8.GetString(lineBytes, 0, lineLength);
        onLine(line.TrimStart('\uFEFF'), lineOffset);
    }
}
