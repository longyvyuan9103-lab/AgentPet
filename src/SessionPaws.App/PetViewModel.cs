using System.ComponentModel;
using System.Runtime.CompilerServices;

using SessionPaws.App.Services;
using SessionPaws.Core;

using Media = System.Windows.Media;

namespace SessionPaws.App;

public sealed class PetViewModel : INotifyPropertyChanged
{
    private static readonly Media.Brush DeepSeekBrush =
        new Media.SolidColorBrush(Media.Color.FromRgb(77, 171, 247));
    private static readonly Media.Brush ClaudeBrush =
        new Media.SolidColorBrush(Media.Color.FromRgb(229, 151, 104));
    private static readonly Media.Brush CodexBrush =
        new Media.SolidColorBrush(Media.Color.FromRgb(105, 219, 154));
    private static readonly Media.Brush GenericBrush =
        new Media.SolidColorBrush(Media.Color.FromRgb(178, 187, 206));

    private readonly PetSpeechComposer _speechComposer = new();
    private Media.Brush _skinBrush = GenericBrush;
    private string _activityText = "等待 Agent";
    private string _modelText = "尚未检测到活动会话";
    private string _sessionText = "监听 Claude Code / Codex";
    private string _todayText = "今日 Token  0";
    private string _todayCostText = "今日费用  未配置";
    private string _lastTurnText = "上轮  暂无";
    private string _badgeText = "1";
    private bool _showModel = true;
    private bool _showSession = true;
    private bool _showTokens = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Media.Brush SkinBrush
    {
        get => _skinBrush;
        private set => SetField(ref _skinBrush, value);
    }

    public string ActivityText
    {
        get => _activityText;
        private set => SetField(ref _activityText, value);
    }

    public string ModelText
    {
        get => _modelText;
        private set => SetField(ref _modelText, value);
    }

    public string SessionText
    {
        get => _sessionText;
        private set => SetField(ref _sessionText, value);
    }

    public string TodayText
    {
        get => _todayText;
        private set => SetField(ref _todayText, value);
    }

    public string TodayCostText
    {
        get => _todayCostText;
        private set => SetField(ref _todayCostText, value);
    }

    public string LastTurnText
    {
        get => _lastTurnText;
        private set => SetField(ref _lastTurnText, value);
    }

    public string BadgeText
    {
        get => _badgeText;
        private set => SetField(ref _badgeText, value);
    }

    public bool ShowModel
    {
        get => _showModel;
        private set => SetField(ref _showModel, value);
    }

    public bool ShowSession
    {
        get => _showSession;
        private set => SetField(ref _showSession, value);
    }

    public bool ShowTokens
    {
        get => _showTokens;
        private set => SetField(ref _showTokens, value);
    }

    public void Apply(PetSnapshot snapshot, SessionPawsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings = settings.Normalize();
        SkinBrush = snapshot.SkinId switch
        {
            "deepseek" => DeepSeekBrush,
            "claude" => ClaudeBrush,
            "codex" => CodexBrush,
            _ => GenericBrush,
        };
        ActivityText = snapshot.IsDesktopPresence
            ? snapshot.ActivityText
            : _speechComposer.Compose(snapshot.Activity, settings);
        ModelText = snapshot.ModelText;
        SessionText = snapshot.SessionText;
        TodayText = $"今日 Token  {snapshot.TodayTokens:N0}";
        TodayCostText = snapshot.TodayCostUsd is decimal todayCost
            ? $"今日花费 ≈ ${todayCost:0.0000}"
            : "今日花费  未配置";
        LastTurnText = snapshot.LastTurnCostUsd is decimal lastCost
            ? $"上轮 {snapshot.LastTurnTokens:N0} Token · ≈ ${lastCost:0.0000}"
            : $"上轮 {snapshot.LastTurnTokens:N0} Token · 费用未配置";
        BadgeText = snapshot.SessionCount <= 1 ? "1" : snapshot.SessionCount.ToString();
        ShowModel = settings.ShowModel;
        ShowSession = settings.ShowSession;
        ShowTokens = settings.ShowTokens;
    }

    private void SetField<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}