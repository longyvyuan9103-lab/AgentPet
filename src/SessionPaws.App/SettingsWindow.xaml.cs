using System.Windows;
using System.Windows.Controls;

using SessionPaws.Core;

namespace SessionPaws.App;

public partial class SettingsWindow : Window
{
    private readonly PetSpeechComposer _speechComposer = new();
    private readonly SessionPawsSettings _originalSettings;

    public SettingsWindow(SessionPawsSettings settings)
    {
        InitializeComponent();
        _originalSettings = settings.Normalize();

        ToneCombo.ItemsSource = new[]
        {
            new ToneOption(SpeechTone.Concise, "简洁"),
            new ToneOption(SpeechTone.Gentle, "温柔"),
            new ToneOption(SpeechTone.Playful, "活泼"),
            new ToneOption(SpeechTone.Professional, "专业"),
            new ToneOption(SpeechTone.Dry, "冷淡"),
        };
        ToneCombo.SelectedValuePath = nameof(ToneOption.Value);
        ToneCombo.DisplayMemberPath = nameof(ToneOption.Label);
        ToneCombo.SelectedValue = _originalSettings.Tone;

        NicknameBox.Text = _originalSettings.Nickname;
        SuffixBox.Text = _originalSettings.CustomSuffix;
        CustomStatusLinesBox.Text = _originalSettings.CustomStatusLines;
        SizeSlider.Value = _originalSettings.PetSize;
        ShowModelBox.IsChecked = _originalSettings.ShowModel;
        ShowSessionBox.IsChecked = _originalSettings.ShowSession;
        ShowTokensBox.IsChecked = _originalSettings.ShowTokens;
        UseCommunitySkinsBox.IsChecked = _originalSettings.UseCommunitySkins;

        ToneCombo.SelectionChanged += (_, _) => UpdatePreview();
        NicknameBox.TextChanged += (_, _) => UpdatePreview();
        SuffixBox.TextChanged += (_, _) => UpdatePreview();
        CustomStatusLinesBox.TextChanged += (_, _) => UpdatePreview();
        SizeSlider.ValueChanged += (_, _) => UpdatePreview();
        ShowModelBox.Checked += (_, _) => UpdatePreview();
        ShowModelBox.Unchecked += (_, _) => UpdatePreview();
        ShowSessionBox.Checked += (_, _) => UpdatePreview();
        ShowSessionBox.Unchecked += (_, _) => UpdatePreview();
        ShowTokensBox.Checked += (_, _) => UpdatePreview();
        ShowTokensBox.Unchecked += (_, _) => UpdatePreview();
        UseCommunitySkinsBox.Checked += (_, _) => UpdatePreview();
        UseCommunitySkinsBox.Unchecked += (_, _) => UpdatePreview();
        UpdatePreview();
    }

    public event EventHandler<SessionPawsSettings>? PreviewSettingsChanged;

    public SessionPawsSettings SavedSettings { get; private set; } = new();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        SavedSettings = ReadSettings();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        SavedSettings = _originalSettings;
        DialogResult = false;
    }

    private SessionPawsSettings ReadSettings()
    {
        var tone = ToneCombo.SelectedValue is SpeechTone selected
            ? selected
            : SpeechTone.Gentle;
        return new SessionPawsSettings(
            (int)Math.Round(SizeSlider.Value),
            tone,
            NicknameBox.Text,
            SuffixBox.Text,
            CustomStatusLinesBox.Text,
            ShowModelBox.IsChecked == true,
            ShowSessionBox.IsChecked == true,
            ShowTokensBox.IsChecked == true,
            UseCommunitySkinsBox.IsChecked == true).Normalize();
    }

    private void UpdatePreview()
    {
        if (ToneCombo.SelectedValue is not SpeechTone ||
            PreviewText is null)
        {
            return;
        }

        var settings = ReadSettings();
        SizeValueText.Text = $"{settings.PetSize} px";
        SizeSummaryText.Text = $"{settings.PetSize} px";
        ToneSummaryText.Text = ToneCombo.SelectedItem is ToneOption toneOption
            ? toneOption.Label
            : "温柔";
        SkinSummaryText.Text = settings.UseCommunitySkins
            ? "社区角色皮肤"
            : "原创矢量角色";
        PreviewText.Text = _speechComposer.Compose(
            ActivityKind.Working,
            settings);
        PreviewSettingsChanged?.Invoke(this, settings);
    }

    private sealed record ToneOption(SpeechTone Value, string Label);
}
