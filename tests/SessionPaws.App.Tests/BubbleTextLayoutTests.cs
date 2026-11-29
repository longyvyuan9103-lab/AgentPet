using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using SessionPaws.App.Services;
using SessionPaws.Core;

using Ellipse = System.Windows.Shapes.Ellipse;
using ShapePath = System.Windows.Shapes.Path;

namespace SessionPaws.App.Tests;

public sealed class BubbleTextLayoutTests
{
    [Fact]
    public void BubbleText_StaysInsideClassicSpeechBubble()
    {
        RunOnSta(() =>
        {
            var window = (Window)XamlReader.Parse(LoadBubbleXaml());
            var viewModel = new PetViewModel();
            viewModel.Apply(
                new PetSnapshot(
                    Sequence: 1,
                    ShouldShow: true,
                    SkinId: "deepseek",
                    Activity: ActivityKind.Working,
                    ActivityText: "正在处理 喵",
                    ModelText: "deepseek-flash",
                    SessionText: "Codex · custom",
                    TodayTokens: 206_279_914,
                    TodayCostUsd: 6.3066m,
                    LastTurnTokens: 944_004,
                    LastTurnCostUsd: 0.0274m,
                    SessionCount: 1,
                    IsDesktopPresence: false,
                    Choices: []),
                new SessionPawsSettings());
            window.DataContext = viewModel;

            var root = (FrameworkElement)window.Content;
            var bubblePanel = (FrameworkElement)window.FindName("BubblePanel");
            var defaultPet = (FrameworkElement)window.FindName("DefaultPet");
            var petImage = (Image)window.FindName("PetImage");
            defaultPet.Visibility = Visibility.Collapsed;
            petImage.Visibility = Visibility.Visible;
            petImage.Source = LoadBitmap(Path.Combine(
                FindRepositoryRoot(),
                "skins",
                "Optional",
                "deepseek-whale",
                "DSniang1.png"));
            bubblePanel.Visibility = Visibility.Visible;
            bubblePanel.Margin = new Thickness(
                0,
                272 * WindowLayoutMetrics.CommunityBubbleTopInsetRatio,
                0,
                0);
            var surfaceSize = WindowLayoutMetrics.CalculateSideBubbleSurfaceSize(
                petSize: 272,
                bubbleSize: new Size(bubblePanel.Width, bubblePanel.Height),
                bubbleVisible: true,
                horizontalOverlap:
                    272 * WindowLayoutMetrics.CommunityBubbleHorizontalOverlapRatio,
                topInset:
                    272 * WindowLayoutMetrics.CommunityBubbleTopInsetRatio);
            root.Measure(surfaceSize);
            root.Arrange(new Rect(new Point(0, 0), surfaceSize));
            root.UpdateLayout();

            var canvases = Descendants(bubblePanel)
                .OfType<Canvas>()
                .Where(canvas => canvas.Width == 1026 && canvas.Height == 700)
                .ToArray();
            var canvas = canvases.First(candidate =>
                Descendants(candidate).OfType<TextBlock>().Any());
            var textBounds = Descendants(bubblePanel)
                .OfType<TextBlock>()
                .Where(text => text.Visibility == Visibility.Visible &&
                               !string.IsNullOrWhiteSpace(text.Text))
                .Select(text => GetVisualTextBounds(text, canvas))
                .ToArray();

            Assert.NotEmpty(textBounds);
            foreach (var bounds in textBounds)
            {
                AssertInsideClassicBubble(canvas, bounds);
            }

            var bubbleBounds = bubblePanel
                .TransformToAncestor(root)
                .TransformBounds(new Rect(
                    new Point(0, 0),
                    new Size(bubblePanel.ActualWidth, bubblePanel.ActualHeight)));
            Assert.True(
                new Rect(new Point(0, 0), surfaceSize).Contains(bubbleBounds),
                $"Bubble is clipped by its window. Bubble bounds: {bubbleBounds}; " +
                $"window surface: {surfaceSize}.");

            AssertCommunitySkinBubbleIsBesideArtwork(root, bubblePanel, petImage);
            AssertBubbleTailPointsRight(root, bubblePanel);

            var previewPath = Environment.GetEnvironmentVariable(
                "SESSIONPAWS_BUBBLE_PREVIEW");
            if (!string.IsNullOrWhiteSpace(previewPath))
            {
                var bitmap = new RenderTargetBitmap(
                    (int)Math.Ceiling(surfaceSize.Width),
                    (int)Math.Ceiling(surfaceSize.Height),
                    96,
                    96,
                    PixelFormats.Pbgra32);
                bitmap.Render(root);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                Directory.CreateDirectory(
                    Path.GetDirectoryName(Path.GetFullPath(previewPath))!);
                using var stream = File.Create(previewPath);
                encoder.Save(stream);
            }
        });
    }

    private static void AssertCommunitySkinBubbleIsBesideArtwork(
        FrameworkElement root,
        FrameworkElement bubblePanel,
        Image petImage)
    {
        var source = Assert.IsAssignableFrom<BitmapSource>(petImage.Source);
        var visiblePixels = GetVisiblePixelBounds(source);
        var imageTransform = petImage.TransformToAncestor(root);
        var imageRect = imageTransform.TransformBounds(new Rect(
            new Point(0, 0),
            new Size(petImage.ActualWidth, petImage.ActualHeight)));
        var artwork = new Rect(
            imageRect.Left +
                (visiblePixels.X / (double)source.PixelWidth * imageRect.Width),
            imageRect.Top +
                (visiblePixels.Y / (double)source.PixelHeight * imageRect.Height),
            visiblePixels.Width / (double)source.PixelWidth * imageRect.Width,
            visiblePixels.Height / (double)source.PixelHeight * imageRect.Height);

        var bubbleOutline = Descendants(bubblePanel)
            .OfType<ShapePath>()
            .Where(path => path.Data?.Bounds.Width > 700)
            .Select(path => path
                .TransformToAncestor(root)
                .TransformBounds(path.Data!.Bounds))
            .First();

        Assert.True(
            bubbleOutline.Left < artwork.Left - (artwork.Width * 0.50),
            $"Bubble must occupy the upper-left area beside the artwork. " +
            $"Bubble: {bubbleOutline}; artwork: {artwork}.");
        Assert.True(
            bubbleOutline.Right <= artwork.Left + (artwork.Width * 0.14),
            $"Bubble must stay to the left of the artwork. " +
            $"Bubble: {bubbleOutline}; artwork: {artwork}.");
        Assert.True(
            Math.Abs(bubbleOutline.Top - artwork.Top) <= artwork.Height * 0.05,
            $"Bubble top must align with the artwork's upper-left area. " +
            $"Bubble: {bubbleOutline}; artwork: {artwork}.");
    }

    private static void AssertBubbleTailPointsRight(
        FrameworkElement root,
        FrameworkElement bubblePanel)
    {
        var dots = Descendants(bubblePanel)
            .OfType<Ellipse>()
            .OrderByDescending(ellipse => ellipse.ActualWidth)
            .Select(ellipse => ellipse
                .TransformToAncestor(root)
                .TransformBounds(new Rect(
                    new Point(0, 0),
                    new Size(ellipse.ActualWidth, ellipse.ActualHeight))))
            .ToArray();
        Assert.Equal(3, dots.Length);
        for (var index = 1; index < dots.Length; index++)
        {
            var previous = dots[index - 1];
            var current = dots[index];
            Assert.True(
                current.Width < previous.Width,
                $"Tail bubble {index + 1} must be smaller than the previous one.");
            Assert.True(
                current.Left + (current.Width / 2) >
                previous.Left + (previous.Width / 2),
                $"Tail bubble {index + 1} must move right toward the pet.");
            Assert.True(
                current.Top + (current.Height / 2) >
                previous.Top + (previous.Height / 2),
                $"Tail bubble {index + 1} must move down toward the pet.");
        }
    }

    private static Int32Rect GetVisiblePixelBounds(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(
            source,
            PixelFormats.Bgra32,
            null,
            0);
        var stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        var minX = converted.PixelWidth;
        var minY = converted.PixelHeight;
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < converted.PixelHeight; y++)
        {
            for (var x = 0; x < converted.PixelWidth; x++)
            {
                if (pixels[(y * stride) + (x * 4) + 3] <= 8)
                {
                    continue;
                }

                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        Assert.True(maxX >= minX && maxY >= minY);
        return new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static BitmapSource LoadBitmap(string path)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(path, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static Rect GetVisualTextBounds(TextBlock textBlock, Visual canvas)
    {
        var typeface = new Typeface(
            textBlock.FontFamily,
            textBlock.FontStyle,
            textBlock.FontWeight,
            textBlock.FontStretch);
        var formatted = new FormattedText(
            textBlock.Text,
            CultureInfo.CurrentUICulture,
            textBlock.FlowDirection,
            typeface,
            textBlock.FontSize,
            Brushes.Black,
            VisualTreeHelper.GetDpi(textBlock).PixelsPerDip)
        {
            MaxTextWidth = Math.Max(1, textBlock.ActualWidth),
            MaxTextHeight = Math.Max(1, textBlock.ActualHeight),
            TextAlignment = textBlock.TextAlignment,
        };
        var width = Math.Min(formatted.WidthIncludingTrailingWhitespace, textBlock.ActualWidth);
        var height = Math.Min(formatted.Height, textBlock.ActualHeight);
        var origin = textBlock.TransformToAncestor(canvas).Transform(new Point(0, 0));
        var x = textBlock.TextAlignment switch
        {
            TextAlignment.Center => origin.X + ((textBlock.ActualWidth - width) / 2),
            TextAlignment.Right => origin.X + textBlock.ActualWidth - width,
            _ => origin.X,
        };
        return new Rect(x, origin.Y, width, height);
    }

    private static void AssertInsideClassicBubble(Canvas canvas, Rect bounds)
    {
        const double centerX = 454;
        const double centerY = 247;
        const double safeRadiusX = 350;
        const double safeRadiusY = 210;
        var corners = new[]
        {
            bounds.TopLeft,
            bounds.TopRight,
            bounds.BottomLeft,
            bounds.BottomRight,
        };
        foreach (var corner in corners)
        {
            var normalized =
                Math.Pow((corner.X - centerX) / safeRadiusX, 2) +
                Math.Pow((corner.Y - centerY) / safeRadiusY, 2);
            Assert.True(
                normalized <= 1,
                $"Text escaped the speech-bubble body at " +
                $"({corner.X:0.#}, {corner.Y:0.#}); normalized distance {normalized:0.000}. " +
                $"Canvas: {canvas.Width}×{canvas.Height}.");
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static string LoadBubbleXaml()
    {
        var root = FindRepositoryRoot();
        var xaml = File.ReadAllText(
            Path.Combine(
                root,
                "src",
                "SessionPaws.App",
                "MainWindow.xaml"));
        xaml = Regex.Replace(xaml, "\\s+x:Class=\"[^\"]+\"", string.Empty);
        return Regex.Replace(
            xaml,
            "\\s+(?:Click|MouseLeftButtonDown|MouseLeftButtonUp|MouseMove|" +
            "MouseRightButtonUp|MouseEnter|MouseLeave|SelectionChanged)=\"[^\"]*\"",
            string.Empty);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "SessionPaws.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
        {
            throw new Xunit.Sdk.XunitException(failure.ToString());
        }
    }
}
