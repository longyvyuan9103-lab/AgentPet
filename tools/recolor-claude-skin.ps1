param(
    [string]$SourceDirectory = (
        Join-Path $PSScriptRoot "..\src\SessionPaws.App\Assets\Whale"
    )
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing.Common

if (-not ("SessionPawsSkinRecolorer" -as [type])) {
    $drawingReferences = @(
        [System.Drawing.Bitmap].Assembly.Location
        [System.Drawing.Bitmap].Assembly.GetReferencedAssemblies() |
            ForEach-Object {
                try {
                    [System.Reflection.Assembly]::Load($_).Location
                } catch {
                    $null
                }
            } |
            Where-Object { $_ }
    ) | Select-Object -Unique

    Add-Type -ReferencedAssemblies $drawingReferences -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class SessionPawsSkinRecolorer
{
    public static void Recolor(string sourcePath, string targetPath)
    {
        using var source = new Bitmap(sourcePath);
        using var target = new Bitmap(
            source.Width,
            source.Height,
            PixelFormat.Format32bppArgb);
        var rectangle = new Rectangle(0, 0, source.Width, source.Height);
        var sourceData = source.LockBits(
            rectangle,
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        var targetData = target.LockBits(
            rectangle,
            ImageLockMode.WriteOnly,
            PixelFormat.Format32bppArgb);

        try
        {
            var pixels = new int[Math.Abs(sourceData.Stride) / 4 * source.Height];
            Marshal.Copy(sourceData.Scan0, pixels, 0, pixels.Length);
            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = RecolorPixel(pixels[index]);
            }

            Marshal.Copy(pixels, 0, targetData.Scan0, pixels.Length);
        }
        finally
        {
            source.UnlockBits(sourceData);
            target.UnlockBits(targetData);
        }

        target.Save(targetPath, ImageFormat.Png);
    }

    private static int RecolorPixel(int argb)
    {
        var alpha = (argb >> 24) & 0xFF;
        if (alpha == 0)
        {
            return argb;
        }

        var red = (argb >> 16) & 0xFF;
        var green = (argb >> 8) & 0xFF;
        var blue = argb & 0xFF;
        RgbToHsl(red, green, blue, out var hue, out var saturation, out var lightness);
        if (hue < 185 || hue > 265 || saturation < 0.12)
        {
            return argb;
        }

        var normalized = (hue - 185) / 80;
        var newHue = 18 + normalized * 16;
        var newSaturation = Math.Min(0.88, saturation * 1.02);
        var newLightness = Math.Min(0.96, lightness * 1.035);
        HslToRgb(newHue, newSaturation, newLightness, out var newRed, out var newGreen, out var newBlue);
        return (alpha << 24) | (newRed << 16) | (newGreen << 8) | newBlue;
    }

    private static void RgbToHsl(
        int red,
        int green,
        int blue,
        out double hue,
        out double saturation,
        out double lightness)
    {
        var r = red / 255.0;
        var g = green / 255.0;
        var b = blue / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        lightness = (max + min) / 2;
        if (max == min)
        {
            hue = 0;
            saturation = 0;
            return;
        }

        var delta = max - min;
        saturation = lightness > 0.5
            ? delta / (2 - max - min)
            : delta / (max + min);
        if (max == r)
        {
            hue = ((g - b) / delta + (g < b ? 6 : 0)) * 60;
        }
        else if (max == g)
        {
            hue = ((b - r) / delta + 2) * 60;
        }
        else
        {
            hue = ((r - g) / delta + 4) * 60;
        }
    }

    private static void HslToRgb(
        double hue,
        double saturation,
        double lightness,
        out int red,
        out int green,
        out int blue)
    {
        if (saturation == 0)
        {
            red = green = blue = (int)Math.Round(lightness * 255);
            return;
        }

        var q = lightness < 0.5
            ? lightness * (1 + saturation)
            : lightness + saturation - lightness * saturation;
        var p = 2 * lightness - q;
        var normalizedHue = hue / 360;
        red = (int)Math.Round(Channel(p, q, normalizedHue + 1.0 / 3) * 255);
        green = (int)Math.Round(Channel(p, q, normalizedHue) * 255);
        blue = (int)Math.Round(Channel(p, q, normalizedHue - 1.0 / 3) * 255);
    }

    private static double Channel(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 1.0 / 2) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }
}
"@
}

$files = @(
    @{ Source = "DSniang1.png"; Target = "ClaudeDSniang1.png" },
    @{ Source = "DSniang02.png"; Target = "ClaudeDSniang02.png" },
    @{ Source = "DSniang-happy.png"; Target = "ClaudeDSniang-happy.png" },
    @{ Source = "DSniang-sad.png"; Target = "ClaudeDSniang-sad.png" }
)

foreach ($file in $files) {
    [SessionPawsSkinRecolorer]::Recolor(
        (Join-Path $SourceDirectory $file.Source),
        (Join-Path $SourceDirectory $file.Target)
    )
}

Write-Output "Generated $($files.Count) Claude-themed skin assets in $SourceDirectory"
