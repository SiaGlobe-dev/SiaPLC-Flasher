/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using SiaFlasher.Models;
using SiaFlasher.Services;
using SiaFlasher.ViewModels;
using SiaFlasher.Views;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Composition;
using SiaGlobe.UI.Kit.Contracts;

namespace SiaFlasher;

public partial class App : Application
{
    public static FileLogger? Logger { get; private set; }
    public static bool IsExiting { get; set; }

    private MainViewModel? _vm;
    private MainWindow? _window;
    private SiaUiRuntime? _runtime;
    private FlasherProgramHost? _host;
    private UiPreviewServer? _preview;
    private TrayIcon? _tray;
    private TrayIcons? _trayIcons;
    private NativeMenuItem? _trayOpenItem;
    private NativeMenuItem? _trayExitItem;
    private MainWindowService? _windowService;
    private readonly List<IDisposable> _disposables = new();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Logger = new FileLogger(Program.ProgramId);

            var configService = new ConfigService(Logger, Program.ConfigPathArg);
            configService.Load();
            Localization.Load(Path.Combine(AppContext.BaseDirectory, "lang"), configService.Config.Language, Logger);
            configService.Config.Language = Localization.Language;
            Logger.Info(Localization.F("app.log_start_fmt", Program.ProgramId, AppInfo.Version, AppInfo.BuildMode, AppContext.BaseDirectory));

            var pipeName = ReadPipeName();
            var asm = typeof(App).Assembly;
            var manifestName = asm.GetManifestResourceNames().Single(n => n.EndsWith("ui.manifest.json", StringComparison.Ordinal));
            string manifestJson;
            using (var manifestStream = asm.GetManifestResourceStream(manifestName)!)
            using (var manifestReader = new StreamReader(manifestStream, Encoding.UTF8))
            {
                manifestJson = manifestReader.ReadToEnd();
            }

            _host = new FlasherProgramHost { PipeName = pipeName };
            _runtime = SiaUiBootstrap.Use(
                SiaManifestLoader.Load(manifestJson),
                _host,
                Path.Combine(AppContext.BaseDirectory, "ui.json"),
                Path.Combine(AppContext.BaseDirectory, "config.json"));
            if (!string.IsNullOrWhiteSpace(configService.Config.Language))
            {
                _runtime.SetLanguage(configService.Config.Language);
            }
            if (!string.IsNullOrWhiteSpace(configService.Config.Theme))
            {
                _runtime.SetTheme(configService.Config.Theme);
            }
            if (!_runtime.State.Options.ContainsKey(SiaBuiltInCommands.ShowSensitiveOptionId))
            {
                // Перенос старого hide_ip (true = скрыто) в каноническую положительную
                // опцию ядра showSensitive; дальше источник истины — только ui.json.
                _runtime.SetOptionValue(SiaBuiltInCommands.ShowSensitiveOptionId, JsonValue.Create(!configService.Config.HideIp));
            }
            _runtime.ApplyToApplication();
            KitTheme.SyncFromRuntime();

            var pipeServer = new PipeServer(pipeName, Logger);
            var monitor = new SerialMonitor();
            var flash = new EsptoolFlashService(configService, Logger);
            var nvs = new NvsImageBuilder();
            var discovery = new SerialPortDiscovery();
            var wifiStore = new WifiPrivateStore(Logger);
            wifiStore.EnsureFolder();

            _vm = new MainViewModel(configService, wifiStore, discovery, monitor, flash, nvs, pipeServer, Logger);
            _host.UpdatesRequested = () => _vm.CheckUpdatesCommand.Execute(null);
            _window = new MainWindow(_runtime, _vm);

            var clipboard = new WindowClipboardService();
            clipboard.Attach(_window);
            var dialogs = new WindowFileDialogService();
            dialogs.Attach(_window);
            _windowService = new MainWindowService
            {
                OpenMaximized = configService.Config.OpenMaximized,
            };
            _windowService.Attach(_window);
            var launcher = new SystemLauncherService();

            _vm.AttachWindowServices(clipboard, launcher, dialogs, _windowService);
            _windowService.Shown += () =>
            {
                if (desktop.MainWindow is null)
                {
                    desktop.MainWindow = _window;
                }
            };

            desktop.MainWindow = null;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.Exit += (_, _) => ShutdownAll();

            CreateTray(_window);
            KitTheme.ThemeApplied += OnThemeApplied;
            Localization.LanguageChanged += UpdateTrayLocalization;
            if (!configService.Config.StartInTray)
            {
                _windowService.ShowWindowAsync();
            }

            if (Program.PreviewPort is int previewPort)
            {
                _preview = new UiPreviewServer(
                    _vm,
                    Logger,
                    (theme, outPng) =>
                    {
                        if (_vm.CaptureUiHandler is null)
                        {
                            throw new InvalidOperationException(Localization.T("app.capture_not_ready"));
                        }

                        return _vm.CaptureUiHandler(theme, outPng);
                    },
                    previewPort);
                _preview.Start();
            }

            ScheduleUpdaterCheck();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static string ReadPipeName()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "config.json");
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path, System.Text.Encoding.UTF8));
                if (doc.RootElement.TryGetProperty("pipe_name", out var value)
                    && value.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(value.GetString()))
                {
                    return value.GetString()!.Trim();
                }
            }
        }
        catch
        {
            // default pipe name below
        }

        return "sia.flasher";
    }

    private void CreateTray(MainWindow window)
    {
        try
        {
            WindowIcon? icon = null;
            try
            {
                icon = ThemeIconFactory.Create(KitTheme.Current);
            }
            catch (Exception ex)
            {
                Logger?.Warn(Localization.F("app.log_tray_warn_fmt", ex.Message));
            }

            window.Icon = icon;

            var menu = new NativeMenu();
            _trayOpenItem = new NativeMenuItem(Localization.T("tray.open"));
            _trayOpenItem.Click += (_, _) => _windowService?.ShowWindowAsync();
            menu.Add(_trayOpenItem);
            menu.Add(new NativeMenuItemSeparator());
            _trayExitItem = new NativeMenuItem(Localization.T("tray.exit"));
            _trayExitItem.Click += (_, _) => ExitApplication();
            menu.Add(_trayExitItem);

            _tray = new TrayIcon
            {
                Icon = icon,
                ToolTipText = Localization.T("tray.tooltip"),
                IsVisible = true,
                Menu = menu,
            };
            _tray.Clicked += (_, _) => _windowService?.ShowWindowAsync();

            _trayIcons = new TrayIcons();
            TrayIcon.SetIcons(this, _trayIcons);
            _trayIcons.Add(_tray);
        }
        catch (Exception ex)
        {
            Logger?.Warn(Localization.F("app.log_tray_warn_fmt", ex.Message));
        }
    }

    private void OnThemeApplied(Models.ThemePalette palette)
    {
        try
        {
            var icon = ThemeIconFactory.Create(palette);
            if (_window is not null)
            {
                _window.Icon = icon;
            }

            if (_tray is not null)
            {
                _tray.IsVisible = false;
                _tray.Icon = icon;
                _tray.IsVisible = true;
            }
        }
        catch (Exception ex)
        {
            Logger?.Warn(Localization.F("app.log_tray_warn_fmt", ex.Message));
        }
    }

    private void UpdateTrayLocalization()
    {
        try
        {
            if (_trayOpenItem is not null)
            {
                _trayOpenItem.Header = Localization.T("tray.open");
            }

            if (_trayExitItem is not null)
            {
                _trayExitItem.Header = Localization.T("tray.exit");
            }

            if (_tray is not null)
            {
                _tray.ToolTipText = Localization.T("tray.tooltip");
            }
        }
        catch
        {
            // tray may already be disposed
        }
    }

    private void ExitApplication()
    {
        IsExiting = true;
        try
        {
            _vm?.PersistNow();
        }
        catch
        {
            // saving settings must not block exit
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void ScheduleUpdaterCheck()
    {
        // Автопроверок при запуске нет: SiaSetup открывается только по кнопке человека.
    }

    private void ShutdownAll()
    {
        try
        {
            Localization.LanguageChanged -= UpdateTrayLocalization;
            KitTheme.ThemeApplied -= OnThemeApplied;
            _tray?.Dispose();
            _tray = null;
            _trayOpenItem = null;
            _trayExitItem = null;
        }
        catch
        {
            // tray may already be disposed
        }

        _preview?.Dispose();
        _preview = null;
        _vm?.PersistNow();
        _vm?.Dispose();
        _vm = null;
        Logger?.Info(Localization.T("app.log_exit"));
    }
}
