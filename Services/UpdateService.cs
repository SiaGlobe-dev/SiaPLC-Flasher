/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;

namespace SiaFlasher.Services;

/// <summary>Открывает SiaSetup-SiaPLC.exe из папки основного комплекта SiaPLC.</summary>
public static class UpdateService
{
    public const string SetupFileName = "SiaSetup-SiaPLC.exe";
    public static string InstallDirectory
    {
        get
        {
            var appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            return Directory.GetParent(appDir)?.FullName ?? appDir;
        }
    }
    public static string SetupPath => Path.Combine(InstallDirectory, SetupFileName);

    public static bool Start(bool silent, IAppLogger? log = null)
    {
        _ = silent;
        try
        {
            var setup = SetupPath;
            if (!File.Exists(setup))
            {
                log?.Warn(Localization.T("update.log_missing"));
                return false;
            }
            Process.Start(new ProcessStartInfo(setup)
            {
                WorkingDirectory = InstallDirectory,
                UseShellExecute = true,
            });
            log?.Info(Localization.T("update.log_manual_start"));
            return true;
        }
        catch (Exception ex)
        {
            log?.Warn(Localization.F("update.log_failed_fmt", ex.Message));
            return false;
        }
    }
}
