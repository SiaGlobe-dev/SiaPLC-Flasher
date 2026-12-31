/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media;
using SiaFlasher.Models;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Theming;

namespace SiaFlasher.Services;

/// <summary>
/// Read-only adapter from SiaGlobe.UI.Kit themes to the palette shape used by the
/// Flasher application controls. The catalog, colours and active theme come only
/// from SiaThemeRuntime; no local themes/*.json are read.
/// </summary>
public static class KitTheme
{
    private static ThemePalette? _current;

    public static ThemePalette Current => _current ??= Convert(SiaThemeRuntime.Current);
    public static IReadOnlyList<ThemePalette> Themes => SiaThemeRuntime.Themes.Select(Convert).ToList();
    public static event Action<ThemePalette>? ThemeApplied;

    public static ThemePalette Resolve(string? idOrAlias) => Convert(SiaThemeRuntime.Resolve(idOrAlias));

    public static void Apply(ThemePalette palette)
    {
        var changed = !string.Equals(_current?.Id, palette.Id, StringComparison.OrdinalIgnoreCase);
        _current = palette;
        var runtime = SiaUiBootstrap.Current;
        if (runtime is not null)
        {
            if (!string.Equals(runtime.State.ThemeId, palette.Id, StringComparison.OrdinalIgnoreCase))
                runtime.SetTheme(palette.Id);
            else
                SiaThemeRuntime.Apply(palette.Id);
        }
        else
        {
            SiaThemeRuntime.Apply(palette.Id);
        }

        if (changed) ThemeApplied?.Invoke(palette);
    }

    public static void SyncFromRuntime()
    {
        var next = Convert(SiaThemeRuntime.Current);
        var changed = !string.Equals(_current?.Id, next.Id, StringComparison.OrdinalIgnoreCase);
        _current = next;
        if (changed) ThemeApplied?.Invoke(next);
    }

    private static ThemePalette Convert(SiaThemeSpec t) => new()
    {
        Id = t.Id, DisplayName = t.DisplayName, Order = t.Order, Aliases = t.Aliases, IsHud = t.IsHud,
        Bg = t.Bg, Panel = t.Panel, PanelAlt = t.PanelAlt, Line = t.Line, LineStrong = t.LineStrong,
        Text = t.Text, Muted = t.Muted, Accent = t.Accent, AccentHover = t.AccentHover,
        AccentSoft = t.AccentSoft, AccentText = t.AccentText, Blue = t.Blue, Green = t.Green,
        GreenSoft = t.GreenSoft, Warn = t.Warn, Alarm = t.Alarm, AlarmSoft = t.AlarmSoft,
        Header = t.Header, HeaderText = t.HeaderText, InputBg = t.InputBg, Selection = t.Selection,
        GridLine = t.Line, PrimaryBg = t.PrimaryBg, PrimaryFg = t.PrimaryFg,
        PrimaryBorder = t.PrimaryBorder, PrimaryHoverBg = t.PrimaryHoverBg,
        PrimaryHoverBorder = t.PrimaryHoverBorder, LogoFg = t.LogoFg,
        CardShadow = "", ProgressGradientStart = t.Accent, ProgressGradientEnd = t.AccentHover,
        Monospace = t.Monospace, UiFont = t.UiFont, CardRadius = t.CardRadius,
        ButtonRadius = t.ButtonRadius, CardBorderThickness = t.CardBorderThickness, GridStep = 24,
    };
}
