using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using SessionPaws.Core;

namespace SessionPaws.App.Tests;

public sealed class WindowVisualPreviewTests
{
    [Fact]
    public void SettingsWindow_ConstructsWithCustomControlTheme()
    {
        RunOnSta(() =>
        {
            var window = new SettingsWindow(new SessionPawsSettings());
            try
            {
                Assert.Equal("SessionPaws 设置", window.Title);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void PetMenu_CanParseAndLayoutWithoutStartingTheMonitor()
    {
        RunOnSta(() =>
        {
            var (_, menu) = CreatePetMenu();
            menu.Measure(new Size(276, double.PositiveInfinity));

            Assert.InRange(menu.DesiredSize.Width, 260, 280);
            Assert.True(menu.DesiredSize.Height > 300);
        });
    }

    [Fact]
    public void ThemePreview_CanRenderSettingsAndPetMenu()
    {
        var outputDirectory = Environment.GetEnvironmentVariable(
            "SESSIONPAWS_UI_PREVIEW_DIR");
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return;
        }

        RunOnSta(() =>
        {
            Directory.CreateDirectory(outputDirectory);
            RenderSettingsPreview(outputDirectory);
            RenderPetMenuPreview(outputDirectory);
        });
    }

    private static void RenderSettingsPreview(string outputDirectory)
    {
        var window = (Window)XamlReader.Parse(LoadWindowXaml("SettingsWindow.xaml"));
        var root = (FrameworkElement)window.Content;
        ((TextBlock)window.FindName("PreviewText")).Text = "今天也一起把事情做好吧";
        ((TextBlock)window.FindName("ToneSummaryText")).Text = "温柔";
        ((TextBlock)window.FindName("SizeSummaryText")).Text = "272 px";
        ((TextBlock)window.FindName("SizeValueText")).Text = "272 px";
        ((TextBlock)window.FindName("SkinSummaryText")).Text = "社区角色皮肤";
        ((Slider)window.FindName("SizeSlider")).Value = 272;
        ((CheckBox)window.FindName("ShowModelBox")).IsChecked = true;
        ((CheckBox)window.FindName("ShowSessionBox")).IsChecked = true;
        ((CheckBox)window.FindName("ShowTokensBox")).IsChecked = true;
        ((CheckBox)window.FindName("UseCommunitySkinsBox")).IsChecked = true;
        ((TextBox)window.FindName("NicknameBox")).Text = "小主人";
        ((TextBox)window.FindName("SuffixBox")).Text = "喵";
        var toneCombo = (ComboBox)window.FindName("ToneCombo");
        toneCombo.ItemsSource = new[] { "温柔", "简洁", "活泼", "专业", "冷淡" };
        toneCombo.SelectedIndex = 0;

        var surface = new Size(860, 800);
        root.Measure(surface);
        root.Arrange(new Rect(surface));
        root.UpdateLayout();
        SavePng(
            root,
            surface,
            Path.Combine(outputDirectory, "settings-preview.png"));
    }

    private static void RenderPetMenuPreview(string outputDirectory)
    {
        var (_, menu) = CreatePetMenu();

        menu.Measure(new Size(276, double.PositiveInfinity));
        menu.Arrange(new Rect(
            new Point(0, 0),
            new Size(276, Math.Ceiling(menu.DesiredSize.Height))));
        menu.UpdateLayout();
        SavePng(
            menu,
            new Size(276, Math.Ceiling(menu.DesiredSize.Height)),
            Path.Combine(outputDirectory, "pet-menu-preview.png"));
    }

    private static (Window Window, FrameworkElement Menu) CreatePetMenu()
    {
        var window = (Window)XamlReader.Parse(LoadWindowXaml("MainWindow.xaml"));
        var popup = (Popup)window.FindName("PetMenu");
        var menu = (FrameworkElement)popup.Child;
        ((TextBlock)window.FindName("PetMenuModelText")).Text =
            "Codex · deepseek-flash";
        ((TextBlock)window.FindName("BubbleMenuStateText")).Text =
            "当前隐藏 · 点按展开";
        var combo = (ComboBox)window.FindName("AgentChoiceCombo");
        combo.ItemsSource = new[] { "自动选择", "Codex", "Claude" };
        combo.SelectedIndex = 0;
        return (window, menu);
    }

    private static void SavePng(
        Visual visual,
        Size surface,
        string path)
    {
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(surface.Width)),
            Math.Max(1, (int)Math.Ceiling(surface.Height)),
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static string LoadWindowXaml(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "SessionPaws.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var xaml = File.ReadAllText(
            Path.Combine(
                directory!.FullName,
                "src",
                "SessionPaws.App",
                fileName));
        xaml = Regex.Replace(xaml, "\\s+x:Class=\"[^\"]+\"", string.Empty);
        return Regex.Replace(
            xaml,
            "\\s+(?:Click|MouseLeftButtonDown|MouseLeftButtonUp|MouseMove|" +
            "MouseRightButtonUp|MouseEnter|MouseLeave|SelectionChanged)=\"[^\"]*\"",
            string.Empty);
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
