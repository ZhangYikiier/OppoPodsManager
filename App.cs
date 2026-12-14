using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using OppoPodsManager.Communication;
using OppoPodsManager.Control.Abstractions;
using OppoPodsManager.Control.Subsystems.Desktop;
using OppoPodsManager.Control.Subsystems.Notifications;
using OppoPodsManager.Control.Brands.Oppo;
using OppoPodsManager.Control.Brands.Oppo.Models;
using OppoPodsManager.Control.Core.Models;
using OppoPodsManager.Control.Brands.Vivo;
using OppoPodsManager.Control.Brands.Edifier;
using OppoPodsManager.Control.Brands.Huawei;
using OppoPodsManager.Control.Brands.Xiaomi;
using OppoPodsManager.Control.Brands.Apple;
using OppoPodsManager.UI.MainWindow;
using OppoPodsManager.UI.Toast;
using OppoPodsManager.UI.Tray;
using OppoPodsManager.Assets.UserSettings;
using OppoPodsManager.Assets.Oplus;
using OppoPodsManager.Assets.Localization;

namespace OppoPodsManager;

public sealed partial class App : Application
{
    // 开机自启静默启动：登录启动项带 --minimized 参数时，只创建托盘与设备会话，不显示主窗口。
    // v2.0 曾把这里硬编码成 false，导致自启动后主窗口照常弹出，静默启动失效。
    public static bool IsMinimizedStartup() =>
        Array.Exists(Environment.GetCommandLineArgs(), IsMinimizedArgument);

    private static bool IsMinimizedArgument(string arg) =>
        string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "-minimized", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "/minimized", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase)
        || string.Equals(arg, "/tray", StringComparison.OrdinalIgnoreCase);
    private readonly FrontendState _frontendState = new();
    private ControlManager? _controlManager;
    private ModelCatalog? _modelCatalog;
    private ToastNotificationService? _toastNotifications;
    private TrayIconController? _trayIcon;
    private SettingsManager? _settings;
    private CommandDispatcher? _commandDispatcher;
    private NotificationCoordinator? _notificationCoordinator;
    private DesktopLinkService? _desktopLinks;
    private CancellationTokenSource? _startupCancellation;
#if WINDOWS
    private EventWaitHandle? _showWindowEvent;
#endif
    private IClassicDesktopStyleApplicationLifetime? _desktopLifetime;
    private MainWindow? _mainWindow;
    private Task _windowMemoryReclaimTask = Task.CompletedTask;

    private static string GetSettingsPath()
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OppoPodsManager",
            "settings.json");

    public override void Initialize()
    {
        _settings ??= new SettingsManager(GetSettingsPath());
        LanguageManager.ApplyConfiguredCulture(_settings.Current.Language);
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktopLifetime = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _settings ??= new SettingsManager(GetSettingsPath());
            InstallGlobalExceptionHandlers();
            _desktopLinks = new DesktopLinkService();
            var communication = CommunicationBootstrap.CreateDefault();
            // 应用层只创建一份官方型号目录，供控制层识别和设置页筛选共同使用。
            _modelCatalog = DeviceModelData.LoadCatalog();
            var settingsStore = new SettingsStore(_settings);
            _controlManager = new ControlManager(
                _frontendState,
                new DeviceScanner(communication),
                [new OppoManagerFactory(_modelCatalog), new VivoManagerFactory(), new EdifierManagerFactory(), new HuaweiManagerFactory(), new XiaomiManagerFactory(), new AppleManagerFactory()],
                settingsStore);
            _controlManager.StartMonitoring();
            // 由应用层创建唯一的命令调度器，所有界面入口共享同一控制层调用边界。
            _commandDispatcher = new CommandDispatcher(_controlManager);
            // 由控制层统一判断连接和低电量通知，界面层只负责渲染通知请求。
            _notificationCoordinator = new NotificationCoordinator(_frontendState);
            _toastNotifications = new ToastNotificationService(_notificationCoordinator, _settings);
            _startupCancellation = new CancellationTokenSource();
            var silentStartup = IsMinimizedStartup();
            // 静默启动（--minimized）时延迟创建主窗口，只保留托盘与设备会话；用户双击托盘或再次启动应用时按需创建。
            if (!silentStartup)
            {
                _mainWindow = CreateMainWindow();
                desktop.MainWindow = _mainWindow;
            }
            else
            {
                desktop.MainWindow = null;
            }
            _trayIcon = new TrayIconController(
                desktop,
                _frontendState,
                _controlManager,
                _commandDispatcher,
                _settings,
                GetOrCreateMainWindow);
#if WINDOWS
            StartShowWindowListener(_startupCancellation.Token);
#endif
            // 静默启动时主窗口不会 Opened，初始设备连接改在这里发起，保持开机后自动连接的行为。
            if (silentStartup)
                _ = ConnectInitialDeviceAsync(_startupCancellation.Token);
            desktop.Exit += (_, _) =>
            {
                _startupCancellation?.Cancel();
                _startupCancellation?.Dispose();
                _startupCancellation = null;
#if WINDOWS
                _showWindowEvent?.Dispose();
                _showWindowEvent = null;
#endif
                _toastNotifications?.Dispose();
                _notificationCoordinator?.Dispose();
                _notificationCoordinator = null;
                _trayIcon?.Dispose();
                _trayIcon = null;

                var reclaimTask = _windowMemoryReclaimTask;
                var controlManager = _controlManager;
                _controlManager = null;
                try
                {
                    Task.Run(async () =>
                    {
                        await reclaimTask;
                        if (controlManager is not null)
                            await controlManager.DisposeAsync();
                    }).Wait(TimeSpan.FromSeconds(3));
                }
                catch (Exception ex)
                {
                    Trace.TraceError($"退出清理控制层失败：{ex}");
                }

                _desktopLinks = null;
                _commandDispatcher = null;
                _mainWindow = null;
                _desktopLifetime = null;
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

#if WINDOWS
    private void StartShowWindowListener(CancellationToken cancellationToken)
    {
        try
        {
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowWindowEventName);
            _ = Task.Factory.StartNew(() =>
            {
                var handles = new WaitHandle[] { _showWindowEvent, cancellationToken.WaitHandle };
                while (!cancellationToken.IsCancellationRequested)
                {
                    var signaled = WaitHandle.WaitAny(handles);
                    if (signaled != 0 || cancellationToken.IsCancellationRequested)
                        break;

                    Dispatcher.UIThread.Post(ShowExistingMainWindow);
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (Exception ex)
        {
            Trace.TraceError($"初始化单实例唤醒事件失败：{ex}");
        }
    }

    private void ShowExistingMainWindow()
    {
        var window = GetOrCreateMainWindow();
        if (window is null)
            return;

        window.ShowInTaskbar = true;
        window.Show();
        window.WindowState = WindowState.Normal;
        window.Activate();
    }
#endif

    // 全局异常兜底：通过 Trace 输出供调试器/系统诊断收集，并拦截 UI 线程非致命异常。
    private static void InstallGlobalExceptionHandlers()
    {
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            Trace.TraceError($"UI 线程未处理异常：{e.Exception}");
            e.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Trace.TraceError($"全局未处理异常（IsTerminating={e.IsTerminating}）：{e.ExceptionObject}");
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Trace.TraceError($"未观察到的后台任务异常：{e.Exception}");
            e.SetObserved();
        };
    }

    // 创建一个只属于当前显示周期的主窗口，托盘和设备会话不随窗口创建。
    private MainWindow CreateMainWindow()
    {
        var window = new MainWindow(
            _frontendState,
            _controlManager ?? throw new InvalidOperationException("控制器尚未初始化。"),
            _modelCatalog ?? throw new InvalidOperationException("型号目录尚未初始化。"),
            _settings ?? throw new InvalidOperationException("设置管理器尚未初始化。"),
            _commandDispatcher ?? throw new InvalidOperationException("命令调度器尚未初始化。"),
            _desktopLinks,
            RequestApplicationExit,
            ShouldKeepMainWindowAlive,
            ReloadMainWindow);
        window.Opened += OnMainWindowOpened;
        window.Closed += OnMainWindowClosed;
        return window;
    }

    // 主窗口每次打开时只负责触发一次尚未建立的初始设备连接。
    private void OnMainWindowOpened(object? sender, EventArgs e)
    {
        var token = _startupCancellation?.Token ?? CancellationToken.None;
        _ = ConnectInitialDeviceAsync(token);
    }

    // 主窗口关闭后解除桌面生命周期引用，使其控件和渲染资源可以回收。
    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window closedWindow)
        {
            closedWindow.Opened -= OnMainWindowOpened;
            closedWindow.Closed -= OnMainWindowClosed;
        }

        if (!ReferenceEquals(sender, _mainWindow))
            return;

        if (_desktopLifetime is not null && ReferenceEquals(_desktopLifetime.MainWindow, sender))
            _desktopLifetime.MainWindow = null;
        _mainWindow = null;
        _windowMemoryReclaimTask = ReclaimClosedWindowMemoryAsync();
    }

    // 托盘需要主窗口时按需创建，避免恢复已关闭的 Window 实例。
    private Window? GetOrCreateMainWindow()
    {
        if (_desktopLifetime is null || _startupCancellation?.IsCancellationRequested == true)
            return null;

        if (_mainWindow is null)
        {
            _mainWindow = CreateMainWindow();
            _desktopLifetime.MainWindow = _mainWindow;
        }

        return _mainWindow;
    }

    // 主窗口「重新加载」：关闭当前窗口后重建（与托盘唤起同一条路径）。
    // 供仅在窗口构造期应用的设置使用——目前是「窗口模糊（Acrylic）」，
    // 因为 DWM 透明提示/背景着色器在运行期就地改写不可靠，重建窗口才能保证全部界面内容按新设置加载。
    private void ReloadMainWindow()
    {
        // 一次性回调：等旧窗口真正关闭（Closed 已触发、本类的窗口引用已在 OnMainWindowClosed 中清空）
        // 之后再重建，避免受 Closed/_mainWindow 清理的先后时序影响而拿到已关闭的实例。
        void OnClosed(object? sender, EventArgs e)
        {
            if (sender is Window closed)
                closed.Closed -= OnClosed;

            // 延后到下一个 UI 调度周期：不在旧窗口的 Closed 事件栈内创建新窗口，
            // 避免与旧窗口的视觉树拆除、资源回收过程交叠。
            Dispatcher.UIThread.Post(ReopenMainWindow);
        }

        var previous = _mainWindow;
        if (previous is null)
        {
            ReopenMainWindow();
            return;
        }

        previous.Closed += OnClosed;
        previous.Close();
    }

    // 创建并显示新的主窗口（仅在窗口重载路径上调用）。
    private void ReopenMainWindow()
    {
        if (_startupCancellation?.IsCancellationRequested == true)
            return;

        var window = GetOrCreateMainWindow();
        if (window is null)
            return;

        // 与托盘唤起同一路径：静默启动的窗口构造期隐藏了任务栏图标，重建后必须恢复。
        window.ShowInTaskbar = true;
        window.Show();
        window.Activate();
        // 不在这里弹 Toast：窗口刚重建时入队会命中 SukiUI 宿主/管理器的时序问题
        // （新旧宿主争抢同一个 Toast 控件，抛 already has a visual parent，真机已复现）。
    }

    // 响应未启用关闭到托盘时的主窗口关闭请求。
    private void RequestApplicationExit()
    {
        _desktopLifetime?.Shutdown();
    }

    // 从应用设置读取主窗口关闭策略，避免主窗口直接依赖设置键和托盘实现。
    private bool ShouldKeepMainWindowAlive()
        => _settings?.Current.MinimizeToTray == true;

    // 等待 Closed 事件完成后再温和提示回收旧视觉树，避免同步阻塞窗口关闭过程。
    private async Task ReclaimClosedWindowMemoryAsync()
    {
        await Task.Yield();
        await Task.Run(static () =>
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
        });
    }

    // 启动后自动连接首个已连接的 Melody 耳机，复刻原项目的免手动重连体验。
    private async Task ConnectInitialDeviceAsync(CancellationToken cancellationToken)
    {
        if (_controlManager is null || _controlManager.ActiveManager is not null)
            return;

        try
        {
            await _controlManager.ConnectFirstAvailableAsync(cancellationToken);

        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception) {
            // 自动连接失败不阻止窗口和手动重连入口继续可用。
        }
    }
}
