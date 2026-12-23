using System.Diagnostics;
using System.IO;
using System.Text;

namespace PackageDockBar;

public static class StartupService
{
    private const string RegRunPath = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PackageDockBar";

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            var val = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(val);
        }
        catch { return false; }
    }

    public static void SetAutoStart(bool enable)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)
                         ?? Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exe))
                    key.SetValue(ValueName, $"\"{exe}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch { }
    }

    public static void LaunchApp(DockAppEntry app, bool asAdmin = false)
    {
        if (string.IsNullOrWhiteSpace(app.ExecutablePath)) return;

        var psi = new ProcessStartInfo
        {
            FileName = app.ExecutablePath,
            Arguments = app.Arguments ?? "",
            WorkingDirectory = string.IsNullOrWhiteSpace(app.WorkingDirectory)
                ? (Path.GetDirectoryName(app.ExecutablePath) ?? "")
                : app.WorkingDirectory,
            UseShellExecute = true
        };

        if (asAdmin)
            psi.Verb = "runas";

        Process.Start(psi);
    }

    public static void OpenInExplorer(DockAppEntry app)
    {
        var dir = app.IsFolder ? app.WorkingDirectory : (Path.GetDirectoryName(app.ExecutablePath) ?? app.WorkingDirectory);
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            if (!app.IsFolder && File.Exists(app.ExecutablePath))
                Process.Start("explorer.exe", $"/select,\"{app.ExecutablePath}\"");
            else
                Process.Start("explorer.exe", $"\"{dir}\"");
        }
    }

    public static void OpenInTerminal(DockAppEntry app)
    {
        var dir = app.IsFolder ? app.WorkingDirectory : (Path.GetDirectoryName(app.ExecutablePath) ?? app.WorkingDirectory);
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            dir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoExit -Command \"Set-Location -LiteralPath '{dir.Replace("'", "''")}'\"",
            UseShellExecute = true
        });
    }
}
