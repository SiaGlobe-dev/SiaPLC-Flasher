/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SiaFlasher.Controls;
using SiaFlasher.Models;
using SiaFlasher.Services;
using SiaFlasher.ViewModels;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Contracts;
using SiaGlobe.UI.Kit.Controls;
using SiaGlobe.UI.Kit.Windows;

namespace SiaFlasher.Views;

/// <summary>
/// Main Flasher form on SiaGlobe.UI.Kit. The shell and all theme/language/tray controls
/// come from the kit; only application-specific controls live in the body.
/// </summary>
public sealed class MainWindow : SiaShellWindow
{
    private MainViewModel? _vm;
    private UiCaptureService? _capture;
    private LogTextEditor? _serialEditor;
    private LogTextEditor? _appEditor;
    private ScrollViewer? _bodyScroll;
    private DispatcherTimer? _logRefreshTimer;
    private bool _serialLogDirty;
    private bool _appLogDirty;
    private SiaPrivacyToggle? _privacyToggle;

    /// <summary>Ищет кисть темы по ключу ресурса (FlGreenBrush, FlWarnBrush, FlMutedBrush).</summary>
    private sealed class ResourceBrushConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is string key ? Application.Current?.Resources[key] as IBrush : null;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    private static readonly ResourceBrushConverter ResourceBrush = new();

    /// <summary>true → кисть ресурса из параметра (по умолчанию FlAlarmBrush), false → обычный цвет текста.</summary>
    private sealed class WarningBrushConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool on = value is bool b && b;
            string key = on ? (parameter as string ?? "FlAlarmBrush") : "FlTextBrush";
            return Application.Current?.Resources[key] as IBrush;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    private sealed class BoldWeightConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is bool b && b ? FontWeight.Bold : FontWeight.Normal;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    private static readonly WarningBrushConverter WarningBrush = new();
    private static readonly BoldWeightConverter BoldWeight = new();

    public MainWindow(SiaUiRuntime runtime, MainViewModel vm) : base(runtime)
    {
        _vm = vm;
        Width = 1400;
        Height = 980;
        MinWidth = 1100;
        MinHeight = 700;
        DataContext = vm;
        // Штатный глазик приватности Kit — единственное место, где меняется показ
        // чувствительных данных (опция ядра showSensitive). Своей кнопки в теле нет.
        _privacyToggle = new SiaPrivacyToggle(runtime);
        SetHeaderRight(_privacyToggle);
        vm.ShowSensitiveHandler = shown => Runtime.SetOptionValue(
            SiaBuiltInCommands.ShowSensitiveOptionId, JsonValue.Create(shown));
        Body = BuildBody();

        _capture = new UiCaptureService(this, vm);
        _logRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _logRefreshTimer.Tick += (_, _) => FlushLogEditors();

        vm.CaptureUiHandler = (theme, outPng) => _capture.CaptureAsync(theme, outPng);
        vm.CaptureSettingsHandler = CaptureSettingsAsync;
        vm.ShowSettingsHandler = ShowSettings;
        vm.SelectUiLanguageHandler = code => Runtime.SetLanguage(code);
        vm.CloseSettingsHandler = () => CurrentSettingsWindow?.Close();
        vm.SettingsOpenHandler = () => CurrentSettingsWindow is { IsVisible: true };
        vm.SerialLines.CollectionChanged += OnSerialLinesChanged;
        vm.AppLog.CollectionChanged += OnAppLogChanged;
        vm.PropertyChanged += OnViewModelPropertyChanged;
        vm.UpdateLaunchIssue += OnUpdateLaunchIssue;
        KitTheme.ThemeApplied += OnThemeApplied;
        SyncPrivacyFromRuntime();

        Opened += (_, _) =>
        {
            RefreshLogEditors(autoScroll: false);
            Dispatcher.UIThread.Post(ResetBodyScroll, DispatcherPriority.Loaded);
        };
        Closing += OnWindowClosing;
    }

    protected override void OnRuntimeChanged()
    {
        base.OnRuntimeChanged();
        if (_vm is null) return;
        KitTheme.SyncFromRuntime();
        SyncPrivacyFromRuntime();
        _vm.ApplyTheme(Runtime.State.ThemeId, persist: false);
        if (!string.Equals(Localization.Language, Runtime.State.Language, StringComparison.OrdinalIgnoreCase))
            _vm.SetLanguage(Runtime.State.Language, persist: true);
        else
            _vm.RefreshLocalization();
        Body = BuildBody();
        RefreshLogEditors(autoScroll: false);
        Dispatcher.UIThread.Post(ResetBodyScroll, DispatcherPriority.Loaded);
    }

    private void ResetBodyScroll()
    {
        if (_bodyScroll is not null) _bodyScroll.Offset = new Vector(0, 0);
    }

    private void OnUpdateLaunchIssue(SiaGlobe.UI.Kit.Updates.SiaSetupLaunchResult launch)
    {
        void Show() => _ = SiaUpdateNoticeWindow.ShowAsync(this, Runtime, launch);
        if (Dispatcher.UIThread.CheckAccess()) Show();
        else Dispatcher.UIThread.Post(Show);
    }

    /// <summary>
    /// Единый источник приватности — положительная опция ядра showSensitive:
    /// false (глазик перечёркнут) — IP, SSID и пути скрыты; true — показаны.
    /// </summary>
    private void SyncPrivacyFromRuntime()
    {
        if (_vm is null) return;
        JsonNode? node = Runtime.GetOptionValue(SiaBuiltInCommands.ShowSensitiveOptionId);
        bool shown = node is JsonValue value && value.TryGetValue(out bool b) && b;
        if (_vm.HideIp != !shown)
        {
            _vm.HideIp = !shown;
        }
    }

    /// <summary>
    /// Штатный индикатор COM-порта на месте прежней кнопки скрытия IP: точка состояния,
    /// имя выбранного порта и подпись. Ничего не переключает — только показывает.
    /// </summary>
    private static Control BuildComIndicator(MainViewModel vm)
    {
        var dot = new Ellipse
        {
            Width = 10,
            Height = 10,
            VerticalAlignment = VerticalAlignment.Center,
        };
        dot.Bind(Shape.FillProperty, new Binding(nameof(MainViewModel.ComIndicatorBrushKey)) { Converter = ResourceBrush });
        ToolTip.SetTip(dot, vm.ComIndicatorTooltip);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(dot);
        var port = MakeBound(nameof(MainViewModel.ComIndicatorPort));
        port.FontWeight = FontWeight.SemiBold;
        row.Children.Add(port);
        row.Children.Add(MakeBound(nameof(MainViewModel.ComIndicatorState), "small"));

        var badge = new Border
        {
            Name = "ComPortIndicator",
            Child = row,
            Background = Brush("FlPanelAltBrush"),
            BorderBrush = Brush("FlLineBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(KitTheme.Current.ButtonRadius),
            Padding = new Thickness(10, 5),
            VerticalAlignment = VerticalAlignment.Center,
        };
        badge.Bind(ToolTip.TipProperty, new Binding(nameof(MainViewModel.ComIndicatorTooltip)));
        return badge;
    }

    private static IBrush? Brush(string key) => Application.Current?.Resources[key] as IBrush;

    private static Border Card(Control child) => new()
    {
        Background = Brush("FlPanelBrush"),
        BorderBrush = Brush("FlLineBrush"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(KitTheme.Current.CardRadius),
        Padding = new Thickness(16, 12),
        Child = child,
    };

    private static TextBlock MakeText(string text, string? cls = null)
    {
        var block = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(cls)) block.Classes.Add(cls);
        return block;
    }

    private static TextBlock MakeBound(string property, string? cls = null)
    {
        var block = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        if (!string.IsNullOrEmpty(cls)) block.Classes.Add(cls);
        block.Bind(TextBlock.TextProperty, new Binding(property));
        return block;
    }

    private static Button MakeButton(string text, System.Windows.Input.ICommand? command = null, string? cls = null, string? tip = null)
    {
        var button = new Button { Content = text, VerticalAlignment = VerticalAlignment.Center };
        if (command is not null) button.Command = command;
        if (!string.IsNullOrEmpty(cls)) button.Classes.Add(cls);
        if (!string.IsNullOrEmpty(tip)) ToolTip.SetTip(button, tip);
        return button;
    }

    private static Button MakeBoundButton(string contentProperty, System.Windows.Input.ICommand? command = null, string? cls = null, string? tip = null)
    {
        var button = MakeButton("", command, cls, tip);
        button.Bind(ContentControl.ContentProperty, new Binding(contentProperty));
        return button;
    }

    private static Grid MakeGrid(string columns, string? rows = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(columns) };
        if (!string.IsNullOrEmpty(rows)) grid.RowDefinitions = new RowDefinitions(rows);
        return grid;
    }

    private static TextBox BoundBox(string property, bool readOnly = false, string? placeholder = null)
    {
        var box = new TextBox { IsReadOnly = readOnly, VerticalAlignment = VerticalAlignment.Center, MinHeight = 34 };
        box.Bind(TextBox.TextProperty, new Binding(property) { Mode = BindingMode.TwoWay });
        return box;
    }

    private Control BuildBody()
    {
        var vm = _vm!;
        var root = new StackPanel { Margin = new Thickness(18, 14, 18, 18), Spacing = 12 };
        // Результат обновления (SiaSetup открыт или не найден) всегда виден в теле окна.
        var updateNotice = MakeBound(nameof(MainViewModel.UpdateStatusText), "small");
        updateNotice.Name = "UpdateStatusNotice";
        updateNotice.FontWeight = FontWeight.SemiBold;
        updateNotice.TextWrapping = TextWrapping.Wrap;
        root.Children.Add(updateNotice);

        // ---- Board, port and firmware -------------------------------------
        var top = new StackPanel { Spacing = 8 };
        var boardRow = MakeGrid("Auto,170,Auto,*,Auto,Auto,Auto");
        boardRow.ColumnSpacing = 8;
        boardRow.Children.Add(MakeText(Localization.T("ui.board"), "caption"));
        var boards = new ComboBox { ItemsSource = vm.Boards, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
        boards.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(MainViewModel.SelectedBoard)) { Mode = BindingMode.TwoWay });
        Grid.SetColumn(boards, 1); boardRow.Children.Add(boards);
        var portCaption = MakeText(Localization.T("ui.com_port"), "caption"); Grid.SetColumn(portCaption, 2); boardRow.Children.Add(portCaption);
        var ports = new ComboBox { ItemsSource = vm.Ports, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
        ports.ItemTemplate = new FuncDataTemplate<SerialPortInfo>((port, _) => new TextBlock { Text = port?.DisplayName ?? "" });
        ports.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(MainViewModel.SelectedPort)) { Mode = BindingMode.TwoWay });
        Grid.SetColumn(ports, 3); boardRow.Children.Add(ports);
        var refresh = MakeButton(Localization.T("ui.refresh"), vm.RefreshPortsCommand, tip: Localization.T("ui.refresh_tip"));
        Grid.SetColumn(refresh, 4); boardRow.Children.Add(refresh);
        var stateText = MakeBound(nameof(MainViewModel.StateText)); stateText.FontWeight = FontWeight.SemiBold;
        Grid.SetColumn(stateText, 5); boardRow.Children.Add(stateText);
        // На месте прежней кнопки «IP скрыт» — индикатор COM-порта.
        var comIndicator = BuildComIndicator(vm);
        Grid.SetColumn(comIndicator, 6); boardRow.Children.Add(comIndicator);
        top.Children.Add(boardRow);

        var firmwareRow = MakeGrid("Auto,*,Auto,Auto,Auto");
        firmwareRow.ColumnSpacing = 8;
        firmwareRow.Children.Add(MakeText(Localization.T("ui.firmware"), "caption"));
        var firmware = BoundBox(nameof(MainViewModel.FirmwarePath));
        Grid.SetColumn(firmware, 1); firmwareRow.Children.Add(firmware);
        var browse = MakeButton(Localization.T("ui.browse"), vm.BrowseFirmwareCommand); Grid.SetColumn(browse, 2); firmwareRow.Children.Add(browse);
        var force = MakeButton(Localization.T("ui.file_set"), vm.ToggleForceFileSetCommand, tip: Localization.T("ui.file_set_tip"));
        Grid.SetColumn(force, 3); firmwareRow.Children.Add(force);
        var pack = MakeButton(Localization.T("ui.pack_zip"), vm.PackZipCommand, tip: Localization.T("ui.pack_zip_tip"));
        Grid.SetColumn(pack, 4); firmwareRow.Children.Add(pack);
        top.Children.Add(firmwareRow);

        // Сводка о выбранной прошивке. Когда у плана есть подсказка о наборе файлов —
        // текст красный (цвет темы FlAlarmBrush) и жирный; обычные сообщения не меняются.
        var imageSummary = MakeBound(nameof(MainViewModel.ImageSummary));
        imageSummary.TextWrapping = TextWrapping.Wrap;
        imageSummary.Bind(TextBlock.ForegroundProperty, new Binding(nameof(MainViewModel.HasPlanHint)) { Converter = WarningBrush });
        imageSummary.Bind(TextBlock.FontWeightProperty, new Binding(nameof(MainViewModel.HasPlanHint)) { Converter = BoldWeight });
        top.Children.Add(imageSummary);
        var zipRow = MakeGrid("Auto,*"); zipRow.ColumnSpacing = 8;
        zipRow.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.HasZipSaved)));
        zipRow.Children.Add(MakeText(Localization.T("zip.saved_here"), "caption"));
        var zipPath = BoundBox(nameof(MainViewModel.ZipSavedFolder), readOnly: true);
        Grid.SetColumn(zipPath, 1); zipRow.Children.Add(zipPath);
        top.Children.Add(zipRow);
        var zipStatus = MakeBound(nameof(MainViewModel.ZipStatusText)); zipStatus.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.HasZipStatus)));
        top.Children.Add(zipStatus);

        var actionRow = MakeGrid("Auto,120,Auto,120,*");
        actionRow.ColumnSpacing = 6;
        actionRow.Children.Add(MakeText(Localization.T("ui.flash_baud"), "caption"));
        var flashBaud = new ComboBox { ItemsSource = vm.FlashBauds, HorizontalAlignment = HorizontalAlignment.Stretch };
        flashBaud.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(MainViewModel.SelectedFlashBaud)) { Mode = BindingMode.TwoWay });
        Grid.SetColumn(flashBaud, 1); actionRow.Children.Add(flashBaud);
        var monitorBaudCaption = MakeText(Localization.T("ui.monitor_baud"), "caption"); Grid.SetColumn(monitorBaudCaption, 2); actionRow.Children.Add(monitorBaudCaption);
        var monitorBaud = new ComboBox { ItemsSource = vm.MonitorBauds, HorizontalAlignment = HorizontalAlignment.Stretch };
        monitorBaud.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(MainViewModel.SelectedMonitorBaud)) { Mode = BindingMode.TwoWay });
        Grid.SetColumn(monitorBaud, 3); actionRow.Children.Add(monitorBaud);
        top.Children.Add(actionRow);
        var buttonRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right };
        buttonRow.Children.Add(MakeBoundButton(nameof(MainViewModel.MonitorToggleText), vm.ToggleMonitorCommand));
        buttonRow.Children.Add(MakeButton(Localization.T("ui.format_board"), vm.FormatBoardCommand, tip: Localization.T("ui.format_board_tip")));
        buttonRow.Children.Add(MakeButton(Localization.T("ui.restart_board"), vm.RestartBoardCommand, tip: Localization.T("ui.restart_board_tip")));
        buttonRow.Children.Add(MakeButton(Localization.T("ui.flash"), vm.FlashCommand, "primary", Localization.T("ui.flash_tip")));
        top.Children.Add(buttonRow);
        root.Children.Add(Card(top));

        // ---- Progress ------------------------------------------------------
        var progress = new StackPanel { Spacing = 8 };
        var progressHeader = MakeGrid("*,Auto");
        var progressTitle = new StackPanel { Spacing = 2 };
        progressTitle.Children.Add(MakeBound(nameof(MainViewModel.ProgressCardCaption), "caption"));
        var title = MakeBound(nameof(MainViewModel.ProgressTitle)); title.FontWeight = FontWeight.SemiBold; progressTitle.Children.Add(title);
        progressHeader.Children.Add(progressTitle);
        var percent = MakeBound(nameof(MainViewModel.ProgressPercentText)); percent.FontWeight = FontWeight.Bold; percent.FontSize = 28;
        Grid.SetColumn(percent, 1); progressHeader.Children.Add(percent);
        progress.Children.Add(progressHeader);
        var bar = new FirmwareProgressControl
        {
            Height = 18,
            Accent = Brush("FlAccentBrush"),
            Track = Brush("FlPanelAltBrush"),
            Line = Brush("FlLineBrush"),
            GradientStart = Brush("FlAccentBrush"),
            GradientEnd = Brush("FlAccentHoverBrush"),
        };
        bar.Bind(FirmwareProgressControl.ProgressProperty, new Binding(nameof(MainViewModel.ProgressPercent)));
        bar.Bind(FirmwareProgressControl.IsBusyProperty, new Binding(nameof(MainViewModel.IsFlashingState)));
        bar.Bind(FirmwareProgressControl.HudModeProperty, new Binding(nameof(MainViewModel.IsHudTheme)));
        progress.Children.Add(bar);
        var stages = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        foreach (var stage in vm.Stages)
        {
            var part = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, DataContext = stage };
            var mark = new TextBlock { FontWeight = FontWeight.Bold };
            mark.Bind(TextBlock.TextProperty, new Binding(nameof(StageViewModel.StateText)));
            part.Children.Add(mark);
            var stageTitle = new TextBlock();
            stageTitle.Bind(TextBlock.TextProperty, new Binding(nameof(StageViewModel.Title)));
            part.Children.Add(stageTitle);
            stages.Children.Add(part);
        }
        progress.Children.Add(stages);
        var detail = MakeBound(nameof(MainViewModel.ProgressDetail)); detail.TextWrapping = TextWrapping.Wrap; progress.Children.Add(detail);
        root.Children.Add(Card(progress));

        // ---- Board IP and Wi-Fi --------------------------------------------
        var middle = MakeGrid("1.22*,1*"); middle.ColumnSpacing = 12;
        var ip = new StackPanel { Spacing = 6 };
        ip.Children.Add(MakeBound(nameof(MainViewModel.IpCardCaption), "caption"));
        var noIp = MakeText(Localization.T("ui.no_ip_yet")); noIp.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.NoBoardIp))); ip.Children.Add(noIp);
        var url = MakeBound(nameof(MainViewModel.DisplayBoardUrl)); url.FontSize = 26; url.FontWeight = FontWeight.Bold; url.TextWrapping = TextWrapping.Wrap;
        url.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.HasBoardIp))); ip.Children.Add(url);
        var ipActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var copyIp = MakeButton(Localization.T("ui.copy_ip"), vm.CopyIpCommand); copyIp.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.HasBoardIp))); ipActions.Children.Add(copyIp);
        var openPanel = MakeButton(Localization.T("ui.open_panel"), vm.OpenPanelCommand); openPanel.Bind(IsVisibleProperty, new Binding(nameof(MainViewModel.HasBoardIp))); ipActions.Children.Add(openPanel);
        ipActions.Children.Add(MakeBound(nameof(MainViewModel.CopyStatusText), "small"));
        ip.Children.Add(ipActions);
        middle.Children.Add(Card(ip));

        var wifi = new StackPanel { Spacing = 6 };
        wifi.Children.Add(MakeBound(nameof(MainViewModel.WifiCardCaption), "caption"));
        var wifiRow = MakeGrid("*,Auto,Auto"); wifiRow.ColumnSpacing = 8;
        var profiles = new ComboBox { ItemsSource = vm.WifiProfiles, HorizontalAlignment = HorizontalAlignment.Stretch };
        profiles.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(MainViewModel.SelectedWifiProfile)) { Mode = BindingMode.TwoWay });
        wifiRow.Children.Add(profiles);
        var saveWifi = MakeButton(Localization.T("ui.save"), vm.SaveWifiProfileCommand, tip: Localization.T("ui.save_profile_tip")); Grid.SetColumn(saveWifi, 1); wifiRow.Children.Add(saveWifi);
        var deleteWifi = MakeButton(Localization.T("ui.delete"), vm.DeleteWifiProfileCommand); Grid.SetColumn(deleteWifi, 2); wifiRow.Children.Add(deleteWifi);
        wifi.Children.Add(wifiRow);
        var creds = MakeGrid("*,*"); creds.ColumnSpacing = 10;
        var ssidBox = new StackPanel { Spacing = 4 };
        ssidBox.Children.Add(MakeText(Localization.T("ui.ssid_caption"), "caption"));
        var ssid = BoundBox(nameof(MainViewModel.WifiSsidDisplay)); ssid.Bind(TextBox.IsReadOnlyProperty, new Binding(nameof(MainViewModel.HideIp))); ssidBox.Children.Add(ssid);
        creds.Children.Add(ssidBox);
        var passBox = new StackPanel { Spacing = 4 };
        passBox.Children.Add(MakeText(Localization.T("ui.password_caption"), "caption"));
        var password = BoundBox(nameof(MainViewModel.WifiPassword)); password.PasswordChar = '●'; passBox.Children.Add(password);
        Grid.SetColumn(passBox, 1); creds.Children.Add(passBox);
        wifi.Children.Add(creds);
        var writeRow = MakeGrid("Auto,*"); writeRow.ColumnSpacing = 10;
        writeRow.Children.Add(MakeButton(Localization.T("ui.write_wifi"), vm.WriteWifiCommand, "primary"));
        var wifiStatus = MakeBound(nameof(MainViewModel.WifiStatusText)); wifiStatus.TextWrapping = TextWrapping.Wrap; Grid.SetColumn(wifiStatus, 1); writeRow.Children.Add(wifiStatus);
        wifi.Children.Add(writeRow);
        wifi.Children.Add(MakeBound(nameof(MainViewModel.WifiSummaryText), "small"));
        var wifiCard = Card(wifi); Grid.SetColumn(wifiCard, 1); middle.Children.Add(wifiCard);
        root.Children.Add(middle);

        // ---- Logs ----------------------------------------------------------
        var logs = MakeGrid("*,*"); logs.ColumnSpacing = 12;
        logs.Children.Add(BuildLogCard(Localization.T("theme.serial_caption"), nameof(MainViewModel.MonitorPortLabel), vm.ToggleAutoScrollCommand, nameof(MainViewModel.AutoScrollLabel), vm.ClearSerialCommand, out _serialEditor));
        var appLog = BuildLogCard(Localization.T("theme.log_title"), null, vm.ToggleAutoScrollCommand, nameof(MainViewModel.AutoScrollLabel), vm.ClearLogCommand, out _appEditor);
        Grid.SetColumn(appLog, 1); logs.Children.Add(appLog);
        root.Children.Add(logs);

        _bodyScroll = new ScrollViewer { Content = root, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        return _bodyScroll;
    }

    private Control BuildLogCard(string caption, string? portProperty, System.Windows.Input.ICommand autoScrollCommand, string autoScrollContentProperty, System.Windows.Input.ICommand clearCommand, out LogTextEditor editor)
    {
        var panel = new StackPanel { Spacing = 6 };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var captionText = MakeText(caption); captionText.FontWeight = FontWeight.SemiBold; header.Children.Add(captionText);
        if (portProperty is not null) header.Children.Add(MakeBound(portProperty, "mono"));
        var auto = MakeBoundButton(autoScrollContentProperty, autoScrollCommand); header.Children.Add(auto);
        header.Children.Add(MakeButton(Localization.T("ui.clear"), clearCommand));
        panel.Children.Add(header);
        editor = new LogTextEditor
        {
            MinHeight = 200,
            MaxHeight = 300,
            Background = Brush("FlInputBgBrush"),
            Foreground = Brush("FlTextBrush"),
            BorderBrush = Brush("FlLineBrush"),
            BorderThickness = new Thickness(1),
        };
        panel.Children.Add(editor);
        return Card(panel);
    }

    private void OnSerialLinesChanged(object? sender, NotifyCollectionChangedEventArgs e) { _serialLogDirty = true; StartLogTimer(); }
    private void OnAppLogChanged(object? sender, NotifyCollectionChangedEventArgs e) { _appLogDirty = true; StartLogTimer(); }
    private void StartLogTimer() { if (_logRefreshTimer is { IsEnabled: false }) _logRefreshTimer.Start(); }

    private void FlushLogEditors()
    {
        if (_logRefreshTimer is not null) _logRefreshTimer.Stop();
        if (_serialLogDirty) { _serialLogDirty = false; _serialEditor?.SetLines(_vm!.SerialLines, _vm.AutoScroll); }
        if (_appLogDirty) { _appLogDirty = false; _appEditor?.SetLines(_vm!.AppLog, _vm.AutoScroll); }
    }

    private void RefreshLogEditors(bool autoScroll)
    {
        if (_logRefreshTimer is null) return;
        _logRefreshTimer.Stop();
        _serialLogDirty = false;
        _appLogDirty = false;
        _serialEditor?.SetLines(_vm!.SerialLines, autoScroll);
        _appEditor?.SetLines(_vm!.AppLog, autoScroll);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HideIp)) RefreshLogEditors(autoScroll: false);
    }

    private void OnThemeApplied(ThemePalette palette)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _serialEditor?.RefreshColors();
            _appEditor?.RefreshColors();
        });
    }

    private async Task<JsonObject> CaptureSettingsAsync(string? theme, string? language, string? outPng)
    {
        if (!string.IsNullOrWhiteSpace(language) && !string.Equals(language, Runtime.State.Language, StringComparison.OrdinalIgnoreCase))
            Runtime.SetLanguage(language!);
        if (!string.IsNullOrWhiteSpace(theme)) _vm?.ApplyThemeForCapture(theme);
        var window = OpenSettings();
        window.Activate();
        var result = await _capture!.CaptureWindowAsync(window, theme, outPng, "settings");
        result["settings_open"] = CurrentSettingsWindow is { IsVisible: true };
        result["language"] = Localization.Language;
        return result;
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_vm is null) return;
        if (!App.IsExiting)
        {
            e.Cancel = true;
            CurrentSettingsWindow?.Hide();
            Hide();
            _vm.AddAppLog(Localization.T("log.window_minimized"), LogKind.Info);
            return;
        }

        if (_logRefreshTimer is not null) _logRefreshTimer.Stop();
        _vm.SerialLines.CollectionChanged -= OnSerialLinesChanged;
        _vm.AppLog.CollectionChanged -= OnAppLogChanged;
        _vm.PropertyChanged -= OnViewModelPropertyChanged;
        _vm.UpdateLaunchIssue -= OnUpdateLaunchIssue;
        KitTheme.ThemeApplied -= OnThemeApplied;
        _vm.PersistNow();
    }
}
