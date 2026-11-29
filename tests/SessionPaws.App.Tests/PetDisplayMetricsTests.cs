using SessionPaws.App.Services;

namespace SessionPaws.App.Tests;

public sealed class PetDisplayMetricsTests
{
    [Theory]
    [InlineData(272, 1.0, 1.0, 272)]
    [InlineData(272, 1.5, 1.5, 408)]
    [InlineData(320, 2.0, 2.0, 640)]
    [InlineData(180, 1.25, 1.5, 270)]
    [InlineData(320, 10.0, 10.0, 2048)]
    public void Skin_DecodeWidthFollowsPetSizeAndDpi(
        int petSize,
        double scaleX,
        double scaleY,
        int expected)
    {
        Assert.Equal(
            expected,
            PetDisplayMetrics.CalculateDecodePixelWidth(
                petSize,
                scaleX,
                scaleY));
    }
}