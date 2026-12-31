/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System;
using SiaFlasher.Services;
using SiaGlobe.UI.Kit.Contracts;

namespace SiaFlasher;

/// <summary>Host bridge between SiaGlobe.UI.Kit and the Flasher language, update and logging services.</summary>
public sealed class FlasherProgramHost : ISiaProgramHost
{
    public Action? UpdatesRequested { get; set; }
    public Action<string>? PipeNameChanged { get; set; }
    public string ApplicationId => "SiaPLC-Flasher";
    public string Version => AppInfo.Version;
    public string BuildMode => AppInfo.BuildMode;
    public string BuildTime => "";
    public string BookNumber => "";
    public string GetText(string key) => Localization.T(key);
    public string FormatText(string key, params object[] args)
    {
        try { return string.Format(Localization.T(key), args); }
        catch { return GetText(key); }
    }
    public void SetLanguage(string language) => Localization.SetLanguage(language);
    public string PipeName { get; init; } = "sia.flasher";
    public int CommandCount => 0;
    public event Action<int>? CommandCountChanged { add { } remove { } }

    public string? ExecuteCommand(string command)
    {
        if (command == SiaBuiltInCommands.UpdatesCheck)
        {
            UpdatesRequested?.Invoke();
            return null;
        }
        return null;
    }

    public void WriteLog(string message) => App.Logger?.Info(message);
}
