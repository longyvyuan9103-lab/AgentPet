using System.Threading;
using System.IO;
using System.Windows;

namespace SessionPaws.App;

public partial class App : System.Windows.Application
{
    private const string ShowEventName = @"Local\SessionPaws.Show";
    private const string ExitEventName = @"Local\SessionPaws.Exit";

    private MainWindow? _mainWindow;
    private TrayIconService? _trayIconService;
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _exitEvent;
    private Task? _activationTask;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _singleInstanceMutex = new Mutex(
                initiallyOwned: true,
                name: @"Local\SessionPaws.SingleInstance",
                createdNew: out var createdNew);
            if (!createdNew)
            {
                TrySignalExistingInstance();
                Shutdown();
                return;
            }

            _ownsMutex = true;
            _showEvent = new EventWaitHandle(
                initialState: false,
                EventResetMode.AutoReset,
                ShowEventName);
            _exitEvent = new EventWaitHandle(
                initialState: false,
                EventResetMode.ManualReset,
                ExitEventName);
            _activationTask = Task.Run(ListenForActivation);
            _mainWindow = new MainWindow();
            _trayIconService = new TrayIconService(
                showPet: () => Dispatcher.Invoke(_mainWindow.ShowAndActivate),
                refresh: () => Dispatcher.Invoke(_mainWindow.RefreshNow),
                settings: () => Dispatcher.Invoke(_mainWindow.OpenSettings),
                exit: () => Dispatcher.Invoke(_mainWindow.ExitApplication));
            _mainWindow.Closed += (_, _) => Shutdown();
            _mainWindow.Show();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            System.Windows.MessageBox.Show(
                $"SessionPaws 启动失败。\n\n请检查本地设置和日志目录是否可访问，然后重试。\n\n{exception.GetType().Name}",
                "SessionPaws 启动失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exitEvent?.Set();
        try
        {
            _activationTask?.Wait(TimeSpan.FromMilliseconds(500));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Shutdown must continue even if the listener was already exiting.
        }

        _showEvent?.Dispose();
        _exitEvent?.Dispose();
        _trayIconService?.Dispose();
        if (_ownsMutex)
        {
            _singleInstanceMutex?.ReleaseMutex();
        }

        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void TrySignalExistingInstance()
    {
        try
        {
            using var showEvent = EventWaitHandle.OpenExisting(ShowEventName);
            showEvent.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The first instance is still completing startup.
        }
        catch (UnauthorizedAccessException)
        {
            // Another user's instance must not be controlled.
        }
        catch (IOException)
        {
            // A disappearing event handle should not block startup.
        }
    }

    private void ListenForActivation()
    {
        if (_showEvent is null || _exitEvent is null)
        {
            return;
        }

        try
        {
            var handles = new WaitHandle[] { _showEvent, _exitEvent };
            while (WaitHandle.WaitAny(handles) == 0)
            {
                Dispatcher.BeginInvoke(() => _mainWindow?.ShowAndActivate());
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Normal shutdown.
        }
    }
}
