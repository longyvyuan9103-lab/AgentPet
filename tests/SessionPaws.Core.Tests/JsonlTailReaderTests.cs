using SessionPaws.Core;

namespace SessionPaws.Core.Tests;

public sealed class JsonlTailReaderTests
{
    [Fact]
    public void ReadNewLines_ReturnsOnlyCompleteLinesAndAdvancesOffset()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllText(path, "{\"a\":1}\n{\"b\":2}\n{\"partial\":");

            var first = JsonlTailReader.ReadNewLines(path, 0);
            Assert.Equal(["{\"a\":1}", "{\"b\":2}"], first.Lines);

            File.AppendAllText(path, "3}\n");
            var second = JsonlTailReader.ReadNewLines(path, first.NextOffset);
            Assert.Equal(["{\"partial\":3}"], second.Lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ReadNewLines_HandlesBomAndCrLf()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllBytes(
                path,
                [0xEF, 0xBB, 0xBF, (byte)'{', (byte)'}', (byte)'\r', (byte)'\n']);

            var result = JsonlTailReader.ReadNewLines(path, 0);

            Assert.Equal(["{}"], result.Lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void VisitCompleteLines_SkipsOversizedLineAndContinues()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllText(path, "12345678901234567890\n{\"ok\":true}\n");
            var lines = new List<string>();

            var result = JsonlTailReader.VisitCompleteLines(
                path,
                0,
                (line, _) => lines.Add(line),
                maxLineBytes: 12);

            Assert.Equal(1, result.SkippedOversizedLines);
            Assert.Equal(["{\"ok\":true}"], lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void VisitCompleteLines_WaitsForTerminatorOnUnterminatedOversizedLine()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllText(path, "1234567890");

            var result = JsonlTailReader.VisitCompleteLines(
                path,
                0,
                (_, _) => { },
                maxLineBytes: 4);

            Assert.Equal(0, result.SkippedOversizedLines);
            Assert.Equal(0, result.NextOffset);

            File.AppendAllText(path, "\n{}\n");
            var lines = new List<string>();
            var completed = JsonlTailReader.VisitCompleteLines(
                path,
                result.NextOffset,
                (line, _) => lines.Add(line),
                maxLineBytes: 4);

            Assert.Equal(1, completed.SkippedOversizedLines);
            Assert.Equal(["{}"], lines);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void VisitCompleteLines_HonorsCancellationBeforeReading()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sessionpaws-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllText(path, "{}\n");
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() =>
                JsonlTailReader.VisitCompleteLines(
                    path,
                    0,
                    (_, _) => { },
                    cancellationToken: cancellation.Token));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
