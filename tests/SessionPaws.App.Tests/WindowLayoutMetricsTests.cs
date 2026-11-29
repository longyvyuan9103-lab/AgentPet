using System.Windows;

using SessionPaws.App.Services;

using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfSize = System.Windows.Size;

namespace SessionPaws.App.Tests;

public sealed class WindowLayoutMetricsTests
{
    [Theory]
    [InlineData(180, 196, 196)]
    [InlineData(272, 288, 288)]
    [InlineData(320, 336, 336)]
    public void SurfaceSize_TracksPetSizeWhenBubbleIsClosed(
        int petSize,
        double expectedWidth,
        double expectedHeight)
    {
        var size = WindowLayoutMetrics.CalculateSurfaceSize(
            petSize,
            new WpfSize(302, 150),
            bubbleVisible: false);

        Assert.Equal(expectedWidth, size.Width);
        Assert.Equal(expectedHeight, size.Height);
    }

    [Fact]
    public void SurfaceSize_IncludesBubbleAbovePet()
    {
        var size = WindowLayoutMetrics.CalculateSurfaceSize(
            272,
            new WpfSize(302, 150),
            bubbleVisible: true);

        Assert.Equal(302, size.Width);
        Assert.Equal(374, size.Height);
    }

    [Fact]
    public void SurfaceSize_CommunityArtExpandsToTheLeftBesideThePet()
    {
        const int petSize = 272;
        var size = WindowLayoutMetrics.CalculateSideBubbleSurfaceSize(
            petSize,
            new WpfSize(320, 218),
            bubbleVisible: true,
            horizontalOverlap:
                petSize * WindowLayoutMetrics.CommunityBubbleHorizontalOverlapRatio,
            topInset:
                petSize * WindowLayoutMetrics.CommunityBubbleTopInsetRatio);

        Assert.Equal(493.76, size.Width, precision: 2);
        Assert.Equal(304.32, size.Height, precision: 2);
    }

    [Fact]
    public void ClampTopLeft_KeepsWholeWindowOnScreen()
    {
        var screen = new WpfRect(0, 0, 1920, 1080);

        Assert.Equal(
            new WpfPoint(0, 0),
            WindowLayoutMetrics.ClampTopLeft(
                new WpfPoint(-200, -100),
                300,
                400,
                screen));
        Assert.Equal(
            new WpfPoint(1620, 680),
            WindowLayoutMetrics.ClampTopLeft(
                new WpfPoint(3000, 4000),
                300,
                400,
                screen));
    }

    [Fact]
    public void ClampTopLeftForContent_AllowsTransparentMarginOffscreen()
    {
        var screen = new WpfRect(0, 0, 1920, 1080);
        var pet = new WpfRect(8, 8, 272, 272);

        Assert.Equal(
            new WpfPoint(-8, -8),
            WindowLayoutMetrics.ClampTopLeftForContent(
                new WpfPoint(-100, -100),
                pet,
                screen));
        Assert.Equal(
            new WpfPoint(1640, 800),
            WindowLayoutMetrics.ClampTopLeftForContent(
                new WpfPoint(3000, 3000),
                pet,
                screen));
    }

    [Fact]
    public void PopupPlacement_PrefersLeftOfPetAndStaysInWorkArea()
    {
        var position = WindowLayoutMetrics.CalculatePopupTopLeft(
            new WpfRect(1395, 707, 288, 288),
            new WpfSize(276, 368),
            new WpfRect(0, 0, 1920, 1040));

        Assert.Equal(new WpfPoint(1107, 627), position);
    }

    [Fact]
    public void PopupPlacement_FlipsRightWhenLeftSideHasNoRoom()
    {
        var position = WindowLayoutMetrics.CalculatePopupTopLeft(
            new WpfRect(10, 700, 272, 272),
            new WpfSize(276, 368),
            new WpfRect(0, 0, 1920, 1040));

        Assert.Equal(new WpfPoint(294, 604), position);
    }
}
