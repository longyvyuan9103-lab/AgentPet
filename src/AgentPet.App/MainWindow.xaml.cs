using System.ComponentModel;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

using AgentPet.App.Services;
using AgentPet.Core;

using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

namespace AgentPet.App;

public partial class MainWindow : Window
{
    private readonly AgentLogMonitor _monitor;
    private readonly AgentPetSettingsStore _settingsStore = new();
    private readonly CommunitySkinImageLoader _communitySkins;
    private readonly DispatcherTimer _bubbleTimer;
    private readonly DispatcherTimer _presenceTimer;
    private readonly PetViewModel _viewModel = new();
    private AgentPetSettings _settings;
    private bool _allowClose;
    private bool _bubbleOpen;
    private bool _dragging;
    private bool _pointerDown;
    private bool _userHidden;
    private bool _updatingSurface;
    private bool _updatingAgentChoices;
    private bool _claudeDesktopVisible;
    private bool _communityArtVisible;
    private string? _selectedAgentKey;
    private long _lastSnapshotSequence = -1;
    private long _displaySequence;
    private WpfPoint _pointerStart;
    private WpfPoint _pointerScreenStart;
    private double _windowStartLeft;
    private double _windowStartTop;
    private UIElement? _pointerTarget;
    private PetSnapshot? _lastSnapshot;
    private PetSnapshot? _lastMonitorSnapshot;

    public MainWindow()
    {
        InitializeComponent();
        PetMenu.CustomPopupPlacementCallback = PlacePetMenu;
        _communitySkins = new CommunitySkinImageLoader(
            Path.Combine(AppContext.BaseDirectory, "skins", "Optional"));
        _bubbleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5),
        };
        _bubbleTimer.Tick += BubbleTimer_Tick;
        _presenceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2),
        };
        _presenceTimer.Tick += PresenceTimer_Tick;
        _settings = _settingsStore.Load();
        DataContext = _viewModel;
        ApplySettings();
        SizeChanged += (_, _) => ClampWindowToScreen();
        PositionWindowAtDefaultLocation();
        ((Storyboard)Resources["BreathingStoryboard"]).Begin(this);

        _monitor = new AgentLogMonitor();
        _monitor.SnapshotChanged += Monitor_SnapshotChanged;
        _monitor.Start();
        _presenceTimer.Start();
    }

    public void ShowAndActivate()
    {
        _userHidden = false;
        Show();
        Activate();
        Topmost = true;
    }

    public void RefreshNow()
    {
        _monitor.RefreshNow();
    }

    public void OpenSettings()
    {
        var originalSettings = _settings;
        var dialog = new SettingsWindow(_settings)
        {
            Owner = this,
        };
        EventHandler<AgentPetSettings> previewHandler =
            (_, preview) => ApplySettings(preview);
        dialog.PreviewSettingsChanged += previewHandler;
        try
        {
            if (dialog.ShowDialog() == true)
            {
                var savedSettings = dialog.SavedSettings.Normalize();
                try
                {
                    _settingsStore.Save(savedSettings);
                    _settings = savedSettings;
                }
                catch (Exception exception) when (IsRecoverableStorageException(exception))
                {
                    _settings = originalSettings;
                    System.Windows.MessageBox.Show(
                        this,
                        "设置保存失败。请检查本地应用数据目录是否可写，然后重试。",
                        "AgentPet 设置",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            else
            {
                _settings = originalSettings;
            }

            ApplySettings();
        }
        finally
        {
            dialog.PreviewSettingsChanged -= previewHandler;
        }
    }

    public void ExitApplication()
    {
        _allowClose = true;
        _userHidden = false;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _bubbleTimer.Stop();
        _bubbleTimer.Tick -= BubbleTimer_Tick;
        _presenceTimer.Stop();
        _presenceTimer.Tick -= PresenceTimer_Tick;
        _monitor.SnapshotChanged -= Monitor_SnapshotChanged;
        _monitor.Dispose();
        base.OnClosed(e);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            _userHidden = true;
            HideBubble();
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    private void Monitor_SnapshotChanged(object? sender, PetSnapshot snapshot)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ApplySnapshot(snapshot));
            return;
        }

        ApplySnapshot(snapshot);
    }

    private void BubbleTimer_Tick(object? sender, EventArgs e)
    {
        HideBubble();
    }

    private void PresenceTimer_Tick(object? sender, EventArgs e)
    {
        RefreshClaudeDesktopPresence();
    }

    private void ApplySnapshot(PetSnapshot snapshot)
    {
        if (snapshot.Sequence <= _lastSnapshotSequence)
        {
            return;
        }

        _lastSnapshotSequence = snapshot.Sequence;
        _lastMonitorSnapshot = snapshot;
        ApplyEffectiveSnapshot();
    }

    private void RefreshClaudeDesktopPresence()
    {
        var visible = ClaudeDesktopPresenceDetector.IsAnyClaudeWindowVisible();
        if (visible == _claudeDesktopVisible)
        {
            return;
        }

        _claudeDesktopVisible = visible;
        ApplyEffectiveSnapshot(force: true);
    }

    private static bool IsRecoverableStorageException(Exception exception) =>
        exception is IOException or
            UnauthorizedAccessException or
            SecurityException or
            ArgumentException or
            NotSupportedException;

    private void ApplyEffectiveSnapshot(bool force = false)
    {
        if (_lastMonitorSnapshot is null)
        {
            return;
        }

        var wasShowing = _lastSnapshot?.ShouldShow == true;
        var choices = BuildChoices(_lastMonitorSnapshot);
        var selectedChoice = _selectedAgentKey is not null
            ? choices.FirstOrDefault(choice => choice.Key == _selectedAgentKey)
            : choices.FirstOrDefault(choice =>
                _claudeDesktopVisible &&
                choice.Key == "ClaudeDesktop");
        if (_selectedAgentKey is not null && selectedChoice is null)
        {
            _selectedAgentKey = null;
        }

        var snapshot = AgentChoiceSelection.Apply(
            _lastMonitorSnapshot,
            selectedChoice);
        if (selectedChoice is null)
        {
            snapshot = snapshot with
            {
                IsDesktopPresence = false,
            };
        }

        snapshot = snapshot with
        {
            Choices = choices,
        };
        if (!snapshot.ShouldShow && !_userHidden)
        {
            snapshot = snapshot with
            {
                ShouldShow = true,
                Activity = ActivityKind.Idle,
                ActivityText = "等待 Agent 活动",
            };
        }

        if (!force && snapshot.Sequence < _lastSnapshot?.Sequence)
        {
            return;
        }

        snapshot = snapshot with { Sequence = ++_displaySequence };
        _lastSnapshot = snapshot;
        _viewModel.Apply(snapshot, _settings);
        ApplyPetVisual(snapshot);
        UpdateMultiBadge(snapshot.SessionCount);
        UpdateAgentChoices(choices);
        PetMenuModelText.Text = snapshot.ModelText;

        if (snapshot.ShouldShow && !wasShowing)
        {
            _userHidden = false;
        }

        if (snapshot.ShouldShow && !_userHidden)
        {
            Show();
        }
        else if (!snapshot.ShouldShow)
        {
            HideBubble();
            Hide();
        }
    }

    private void UpdateMultiBadge(int sessionCount)
    {
        if (sessionCount <= 1)
        {
            MultiBadge.Visibility = Visibility.Collapsed;
            return;
        }

        MultiBadgeText.Text = $"x{sessionCount}";
        MultiBadge.Visibility = Visibility.Visible;
    }

    private IReadOnlyList<PetChoice> BuildChoices(PetSnapshot snapshot)
    {
        var choices = snapshot.Choices.ToList();
        if (_claudeDesktopVisible &&
            choices.All(static choice => choice.Key != "ClaudeDesktop"))
        {
            choices.Add(new PetChoice(
                Key: "ClaudeDesktop",
                Label: "Claude · 桌面应用",
                SkinId: "claude",
                Activity: ActivityKind.Idle,
                ActivityText: "Claude 已打开",
                ModelText: "Claude 桌面版",
                SessionText: "Claude · 桌面应用",
                LastTurnTokens: 0,
                LastTurnCostUsd: null,
                IsDesktopPresence: true));
        }

        return choices;
    }

    private void UpdateAgentChoices(IReadOnlyList<PetChoice> choices)
    {
        _updatingAgentChoices = true;
        try
        {
            var items = new List<AgentPickerItem>
            {
                new(null, "自动选择"),
            };
            items.AddRange(choices.Select(choice =>
                new AgentPickerItem(choice.Key, choice.Label)));
            AgentChoiceCombo.ItemsSource = items;
            AgentChoiceCombo.DisplayMemberPath = nameof(AgentPickerItem.Label);
            AgentChoiceCombo.SelectedItem = items.FirstOrDefault(item =>
                item.Key == _selectedAgentKey) ?? items[0];
        }
        finally
        {
            _updatingAgentChoices = false;
        }
    }

    private void PetLayer_MouseRightButtonUp(
        object sender,
        MouseButtonEventArgs e)
    {
        PetMenu.IsOpen = true;
        e.Handled = true;
    }

    private CustomPopupPlacement[] PlacePetMenu(
        System.Windows.Size popupSize,
        System.Windows.Size targetSize,
        WpfPoint offset)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var topLeft = PetLayer.PointToScreen(new WpfPoint(0, 0));
        var bottomRight = PetLayer.PointToScreen(
            new WpfPoint(PetLayer.ActualWidth, PetLayer.ActualHeight));
        var target = new Rect(
            topLeft.X / dpi.DpiScaleX,
            topLeft.Y / dpi.DpiScaleY,
            Math.Max(1, (bottomRight.X - topLeft.X) / dpi.DpiScaleX),
            Math.Max(1, (bottomRight.Y - topLeft.Y) / dpi.DpiScaleY));
        var topLeftPosition = WindowLayoutMetrics.CalculatePopupTopLeft(
            target,
            popupSize,
            SystemParameters.WorkArea);
        return
        [
            new CustomPopupPlacement(
                new WpfPoint(
                    topLeftPosition.X - target.Left,
                    topLeftPosition.Y - target.Top),
                PopupPrimaryAxis.None),
        ];
    }

    private void AgentChoiceCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_updatingAgentChoices ||
            AgentChoiceCombo.SelectedItem is not AgentPickerItem selected)
        {
            return;
        }

        _selectedAgentKey = selected.Key;
        PetMenu.IsOpen = false;
        ApplyEffectiveSnapshot(force: true);
    }

    private void ApplySettings(AgentPetSettings? settings = null)
    {
        _settings = (settings ?? _settings).Normalize();
        PetLayer.Width = _settings.PetSize;
        PetLayer.Height = _settings.PetSize;
        PetImage.Width = _settings.PetSize;
        PetImage.Height = _settings.PetSize;
        DefaultPet.Width = _settings.PetSize;
        DefaultPet.Height = _settings.PetSize;
        UpdateSurfaceSize(preserveAnchor: IsLoaded);
        if (_lastSnapshot is not null)
        {
            _viewModel.Apply(_lastSnapshot, _settings);
            ApplyPetVisual(_lastSnapshot);
        }
    }

    private void ApplyPetVisual(PetSnapshot snapshot)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var decodePixelWidth = PetDisplayMetrics.CalculateDecodePixelWidth(
            _settings.PetSize,
            dpi.DpiScaleX,
            dpi.DpiScaleY);
        if (_settings.UseCommunitySkins &&
            _communitySkins.TryResolve(
                snapshot.SkinId,
                snapshot.Activity,
                decodePixelWidth,
                out var image) &&
            image is not null)
        {
            PetImage.Source = image;
            PetImage.Visibility = Visibility.Visible;
            DefaultPet.Visibility = Visibility.Collapsed;
            SetCommunityArtVisible(true);
            return;
        }

        PetImage.Visibility = Visibility.Collapsed;
        DefaultPet.Visibility = Visibility.Visible;
        SetCommunityArtVisible(false);
        UpdateDefaultPetState(snapshot.Activity);
    }

    private void SetCommunityArtVisible(bool visible)
    {
        if (_communityArtVisible == visible)
        {
            return;
        }

        _communityArtVisible = visible;
        if (_bubbleOpen)
        {
            UpdateSurfaceSize(preserveAnchor: IsLoaded);
        }
    }

    private void UpdateDefaultPetState(ActivityKind activity)
    {
        var fill = activity switch
        {
            ActivityKind.Done => System.Windows.Media.Color.FromRgb(126, 218, 181),
            ActivityKind.Error or ActivityKind.Limit => System.Windows.Media.Color.FromRgb(231, 157, 121),
            _ => System.Windows.Media.Color.FromRgb(98, 200, 181),
        };
        DefaultPetBody.Fill = new SolidColorBrush(fill);
        DefaultPetMouth.Data = Geometry.Parse(
            activity is ActivityKind.Error or ActivityKind.Limit
                ? "M 96,145 Q 112,132 128,145"
                : "M 96,137 Q 112,151 128,137");
    }

    private void PetImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _pointerDown = true;
        _dragging = false;
        _pointerStart = e.GetPosition(this);
        _pointerScreenStart = PointToScreen(_pointerStart);
        _windowStartLeft = Left;
        _windowStartTop = Top;
        _pointerTarget = sender as UIElement;
        _pointerTarget?.CaptureMouse();
        e.Handled = true;
    }

    private void PetImage_MouseMove(object sender, WpfMouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed ||
            (!_pointerDown && !_dragging))
        {
            return;
        }

        var current = e.GetPosition(this);
        if (!_dragging &&
            Math.Abs(current.X - _pointerStart.X) < 5 &&
            Math.Abs(current.Y - _pointerStart.Y) < 5)
        {
            return;
        }

        if (!_dragging)
        {
            _pointerDown = false;
            _dragging = true;
            if (_bubbleOpen)
            {
                HideBubble();
                _pointerScreenStart = PointToScreen(current);
                _windowStartLeft = Left;
                _windowStartTop = Top;
            }

            Cursor = System.Windows.Input.Cursors.SizeAll;
        }

        var currentScreen = PointToScreen(current);
        var dpi = VisualTreeHelper.GetDpi(this);
        Left = _windowStartLeft +
               ((currentScreen.X - _pointerScreenStart.X) / dpi.DpiScaleX);
        Top = _windowStartTop +
              ((currentScreen.Y - _pointerScreenStart.Y) / dpi.DpiScaleY);
        ClampWindowToScreen();
    }

    private void PetImage_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        var shouldToggleBubble = _pointerDown && !_dragging;
        _pointerDown = false;
        _dragging = false;
        _pointerTarget?.ReleaseMouseCapture();
        _pointerTarget = null;
        Cursor = System.Windows.Input.Cursors.Hand;
        if (shouldToggleBubble)
        {
            ToggleBubble();
        }

        e.Handled = true;
    }

    private void ToggleBubble()
    {
        if (_bubbleOpen)
        {
            HideBubble();
            return;
        }

        _bubbleOpen = true;
        BubblePanel.Visibility = Visibility.Visible;
        UpdateBubbleMenuState();
        UpdateSurfaceSize(preserveAnchor: IsLoaded);
        _bubbleTimer.Stop();
        _bubbleTimer.Start();
    }

    private void HideBubble()
    {
        _bubbleTimer.Stop();
        if (!_bubbleOpen && BubblePanel.Visibility == Visibility.Collapsed)
        {
            return;
        }

        _bubbleOpen = false;
        BubblePanel.Visibility = Visibility.Collapsed;
        UpdateBubbleMenuState();
        UpdateSurfaceSize(preserveAnchor: IsLoaded);
    }

    private void UpdateBubbleMenuState()
    {
        if (BubbleMenuStateText is null)
        {
            return;
        }

        BubbleMenuStateText.Text = _bubbleOpen
            ? "当前显示 · 5 秒后自动收起"
            : "当前隐藏 · 点按展开";
    }

    private void UpdateSurfaceSize(bool preserveAnchor)
    {
        if (_updatingSurface)
        {
            return;
        }

        _updatingSurface = true;
        try
        {
            var bubbleHeight = 0.0;
            var bubbleWidth = 0.0;
            var communityTopInset = _settings.PetSize *
                WindowLayoutMetrics.CommunityBubbleTopInsetRatio;
            BubblePanel.HorizontalAlignment = _communityArtVisible
                ? System.Windows.HorizontalAlignment.Left
                : System.Windows.HorizontalAlignment.Right;
            BubblePanel.VerticalAlignment = System.Windows.VerticalAlignment.Top;
            BubblePanel.Margin = _communityArtVisible
                ? new Thickness(0, communityTopInset, 0, 0)
                : new Thickness(0);
            if (_bubbleOpen)
            {
                bubbleHeight = BubblePanel.Height;
                bubbleWidth = BubblePanel.Width;
            }

            var bubbleSize = new System.Windows.Size(bubbleWidth, bubbleHeight);
            var targetSize = _communityArtVisible
                ? WindowLayoutMetrics.CalculateSideBubbleSurfaceSize(
                    _settings.PetSize,
                    bubbleSize,
                    _bubbleOpen,
                    horizontalOverlap: _settings.PetSize *
                        WindowLayoutMetrics.CommunityBubbleHorizontalOverlapRatio,
                    topInset: communityTopInset)
                : WindowLayoutMetrics.CalculateSurfaceSize(
                    _settings.PetSize,
                    bubbleSize,
                    _bubbleOpen);
            var targetWidth = targetSize.Width;
            var targetHeight = targetSize.Height;
            var oldRight = double.IsNaN(Left) ? double.NaN : Left + Width;
            var oldBottom = double.IsNaN(Top) ? double.NaN : Top + Height;

            Width = targetWidth;
            Height = targetHeight;
            if (preserveAnchor &&
                !double.IsNaN(oldRight) &&
                !double.IsNaN(oldBottom))
            {
                Left = oldRight - targetWidth;
                Top = oldBottom - targetHeight;
            }
        }
        finally
        {
            _updatingSurface = false;
        }

        ClampWindowToScreen();
    }

    private void PositionWindowAtDefaultLocation()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 24;
        Top = workArea.Bottom - Height - 24;
        ClampWindowToScreen();
    }

    private void ClampWindowToScreen()
    {
        if (_updatingSurface ||
            double.IsNaN(Left) ||
            double.IsNaN(Top) ||
            double.IsNaN(Width) ||
            double.IsNaN(Height))
        {
            return;
        }

        var screenBounds = SystemParameters.WorkArea;
        var petRect = new Rect(
            Width - WindowLayoutMetrics.SurfacePadding - _settings.PetSize,
            Height - WindowLayoutMetrics.SurfacePadding - _settings.PetSize,
            _settings.PetSize,
            _settings.PetSize);
        var clamped = WindowLayoutMetrics.ClampTopLeftForContent(
            new WpfPoint(Left, Top),
            petRect,
            screenBounds);
        if (Math.Abs(Left - clamped.X) < 0.1 &&
            Math.Abs(Top - clamped.Y) < 0.1)
        {
            return;
        }

        _updatingSurface = true;
        try
        {
            Left = clamped.X;
            Top = clamped.Y;
        }
        finally
        {
            _updatingSurface = false;
        }
    }

    private void PetImage_MouseEnter(object sender, WpfMouseEventArgs e)
    {
        if (sender is UIElement element)
        {
            element.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        }
    }

    private void PetImage_MouseLeave(object sender, WpfMouseEventArgs e)
    {
        if (sender is UIElement element)
        {
            element.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(0.76, TimeSpan.FromMilliseconds(300)));
        }
    }

    private void ShowPet_Click(object sender, RoutedEventArgs e)
    {
        PetMenu.IsOpen = false;
        ShowAndActivate();
    }

    private void ToggleBubble_Click(object sender, RoutedEventArgs e)
    {
        PetMenu.IsOpen = false;
        if (!IsVisible)
        {
            ShowAndActivate();
        }

        ToggleBubble();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        PetMenu.IsOpen = false;
        RefreshNow();
        if (_lastSnapshot is not null)
        {
            _viewModel.Apply(_lastSnapshot, _settings);
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        PetMenu.IsOpen = false;
        OpenSettings();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        PetMenu.IsOpen = false;
        ExitApplication();
    }

    private sealed record AgentPickerItem(string? Key, string Label);
}
