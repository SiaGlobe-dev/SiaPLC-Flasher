/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-AiStudio (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using SiaGlobe.UI.Kit.Updates;

namespace SiaFlasher.Services;

/// <summary>Открывает именной SiaSetup-Core-SiaPLC-Applications.exe из родительской папки комплекта SiaPLC.</summary>
public static class UpdateService
{
    public const string SetupFileName = "SiaSetup-Core-SiaPLC-Applications.exe";
    public static string InstallDirectory
    {
        get
        {
            var appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            return Directory.GetParent(appDir)?.FullName ?? appDir;
        }
    }
    public static string SetupPath => Path.Combine(InstallDirectory, SetupFileName);

    public static SiaSetupLaunchResult Start(bool silent, IAppLogger? log = null)
    {
        _ = silent;
        return SiaSetupLauncher.TryLaunch(AppContext.BaseDirectory, SetupFileName, message =>
        {
            if (message.StartsWith("запущен", StringComparison.Ordinal)) log?.Info(message);
            else log?.Warn(message);
        });
    }
}
