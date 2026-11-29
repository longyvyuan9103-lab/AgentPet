using System.Windows;

using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfSize = System.Windows.Size;

namespace SessionPaws.App.Services;

public static class WindowLayoutMetrics
{
    public const double SurfacePadding = 8;
    public const double BubbleOverlap = 64;
    public const double CommunityBubbleHorizontalOverlapRatio = 0.42;
    public const double CommunityBubbleTopInsetRatio = 0.06;

    public static WpfSize CalculateSurfaceSize(
        int petSize,
        WpfSize bubbleSize,
        bool bubbleVisible,
        double bubbleLeftLead = 0,
        double bubbleOverlap = BubbleOverlap)
    {
        var petSurface = petSize + (SurfacePadding * 2);
        return new WpfSize(
            Math.Max(
                petSurface,
                bubbleVisible
                    ? bubbleSize.Width + Math.Max(0, bubbleLeftLead)
                    : 0),
            petSurface +
            (bubbleVisible
                ? Math.Max(0, bubbleSize.Height - Math.Max(0, bubbleOverlap))
                : 0));
    }

    public static WpfSize CalculateSideBubbleSurfaceSize(
        int petSize,
        WpfSize bubbleSize,
        bool bubbleVisible,
        double horizontalOverlap,
        double topInset)
    {
        var petSurface = petSize + (SurfacePadding * 2);
        if (!bubbleVisible)
        {
            return new WpfSize(petSurface, petSurface);
        }

        var inset = Math.Max(0, topInset);
        var overlap = Math.Clamp(horizontalOverlap, 0, petSurface);
        return new WpfSize(
            Math.Max(petSurface, petSurface + bubbleSize.Width - overlap),
            Math.Max(petSurface + inset, bubbleSize.Height + inset));
    }

    public static WpfPoint ClampTopLeft(
        WpfPoint desiredTopLeft,
        double windowWidth,
        double windowHeight,
        WpfRect screenBounds)
    {
        var maxLeft = screenBounds.Left + screenBounds.Width - windowWidth;
        var maxTop = screenBounds.Top + screenBounds.Height - windowHeight;
        return new WpfPoint(
            Math.Clamp(
                desiredTopLeft.X,
                screenBounds.Left,
                Math.Max(screenBounds.Left, maxLeft)),
            Math.Clamp(
                desiredTopLeft.Y,
                screenBounds.Top,
                Math.Max(screenBounds.Top, maxTop)));
    }

    public static WpfPoint ClampTopLeftForContent(
        WpfPoint desiredTopLeft,
        WpfRect contentInWindow,
        WpfRect screenBounds)
    {
        var minLeft = screenBounds.Left - contentInWindow.Left;
        var maxLeft = screenBounds.Right - contentInWindow.Right;
        var minTop = screenBounds.Top - contentInWindow.Top;
        var maxTop = screenBounds.Bottom - contentInWindow.Bottom;
        return new WpfPoint(
            Math.Clamp(desiredTopLeft.X, minLeft, Math.Max(minLeft, maxLeft)),
            Math.Clamp(desiredTopLeft.Y, minTop, Math.Max(minTop, maxTop)));
    }

    public static WpfPoint CalculatePopupTopLeft(
        WpfRect target,
        WpfSize popup,
        WpfRect workArea)
    {
        var margin = 8.0;
        var desiredLeft = target.Left - popup.Width - 12;
        if (desiredLeft < workArea.Left + margin)
        {
            desiredLeft = target.Right + 12;
        }

        var maxLeft = Math.Max(
            workArea.Left + margin,
            workArea.Right - popup.Width - margin);
        var maxTop = Math.Max(
            workArea.Top + margin,
            workArea.Bottom - popup.Height - margin);
        return new WpfPoint(
            Math.Clamp(desiredLeft, workArea.Left + margin, maxLeft),
            Math.Clamp(
                target.Bottom - popup.Height,
                workArea.Top + margin,
                maxTop));
    }
}
