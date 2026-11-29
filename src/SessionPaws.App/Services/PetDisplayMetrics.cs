namespace SessionPaws.App.Services;

public static class PetDisplayMetrics
{
    public static int CalculateDecodePixelWidth(
        int petSize,
        double dpiScaleX,
        double dpiScaleY)
    {
        var scale = Math.Max(
            1,
            Math.Max(dpiScaleX, dpiScaleY));
        return Math.Clamp(
            (int)Math.Ceiling(petSize * scale),
            1,
            2048);
    }
}