using System.Windows.Media;

namespace PackageDockBar;

public enum PackageSourceType
{
    Scoop,
    Chocolatey,
    CustomFolder
}

public class DockAppEntry
{
    public string Id { get; set; } = string.Empty; // Unique key (e.g. exe path or folder path)
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string PackageName { get; set; } = string.Empty;
    public PackageSourceType Source { get; set; }
    public bool IsFolder => Children.Count > 0;
    public bool IsPinned { get; set; }
    public List<DockAppEntry> Children { get; set; } = new();
    public ImageSource? Icon { get; set; }

    public string SourceBadge => Source switch
    {
        PackageSourceType.Scoop => Loc.T("SourceScoop"),
        PackageSourceType.Chocolatey => Loc.T("SourceChoco"),
        _ => Loc.T("SourceCustom")
    };

    public int TotalExecutableCount => IsFolder
        ? Children.Sum(c => c.TotalExecutableCount)
        : (string.IsNullOrEmpty(ExecutablePath) ? 0 : 1);

    public string TooltipText => IsFolder
        ? $"{Name} ({Loc.F("ToolsCount", TotalExecutableCount)}) • {SourceBadge}"
        : (string.IsNullOrWhiteSpace(Description)
            ? $"{Name}\n{ExecutablePath}"
            : $"{Name}\n{Description}\n{ExecutablePath}");
}
