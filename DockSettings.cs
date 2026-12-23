using System.IO;
using System.Text.Json;

namespace PackageDockBar;

public enum DockEdge
{
    Top,
    Bottom,
    Left,
    Right,
    Floating
}

public class DockSettingsData
{
    public string? Language { get; set; }
    public DockEdge Edge { get; set; } = DockEdge.Top;
    public bool StickAppBar { get; set; } = true;
    public bool AlwaysOnTop { get; set; } = true;
    public bool AutoHide { get; set; } = false;
    public bool LockBar { get; set; } = false;
    public bool ShowLabels { get; set; } = false;
    public bool GroupBySource { get; set; } = true;
    public bool HoverOpenMenus { get; set; } = true;
    public int IconSize { get; set; } = 26;
    public double BarOpacity { get; set; } = 0.95;
    public string ThemeMode { get; set; } = "Acrylic"; // Acrylic, Dark, Light
    public double FloatingLeft { get; set; } = 120;
    public double FloatingTop { get; set; } = 80;
    public bool ScanScoop { get; set; } = true;
    public bool ScanChocolatey { get; set; } = true;
    public bool FilterUninstallers { get; set; } = true;
    public bool ShowRecentsMenu { get; set; } = true;
    public List<string> CustomFolders { get; set; } = new();
    public List<string> PinnedExecutables { get; set; } = new();
    public List<string> PromotedFolders { get; set; } = new();
    public List<string> RecentExecutables { get; set; } = new();
    public Dictionary<string, string> CustomIcons { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> HiddenItems { get; set; } = new();
}

public static class DockSettings
{
    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PackageDockBar");
    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public static DockSettingsData Current { get; private set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var data = JsonSerializer.Deserialize<DockSettingsData>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (data != null)
                {
                    Current = data;
                    return;
                }
            }
        }
        catch { }

        Current = new DockSettingsData();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }
}
