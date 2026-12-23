using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PackageDockBar;

public static class PackageScanner
{
    private static readonly HashSet<string> NoiseExeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "unins000.exe", "uninstall.exe", "uninst.exe", "update.exe", "updater.exe",
        "elevate.exe", "createdump.exe", "crashpad_handler.exe", "vcredist_x64.exe",
        "vcredist_x86.exe", "helper.exe", "shim.exe", "7z.exe", "7za.exe"
    };

    private static bool _filterUninstallers = true;

    private static bool IsNoiseOrUninstallerExe(string exePath, string? packageName = null)
    {
        if (!_filterUninstallers)
            return false;

        var fileName = Path.GetFileName(exePath);
        if (NoiseExeNames.Contains(fileName))
            return true;

        var baseName = Path.GetFileNameWithoutExtension(fileName);
        // Keep intentional uninstaller apps like Bulk Crap Uninstaller (BCUninstaller.exe)
        if (!string.IsNullOrEmpty(packageName) &&
            packageName.Contains("uninstaller", StringComparison.OrdinalIgnoreCase) &&
            baseName.StartsWith("BCU", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (baseName.StartsWith("unins", StringComparison.OrdinalIgnoreCase) ||
            baseName.EndsWith("uninstall", StringComparison.OrdinalIgnoreCase) ||
            baseName.EndsWith("uninstaller", StringComparison.OrdinalIgnoreCase) ||
            baseName.Contains("_uninstall", StringComparison.OrdinalIgnoreCase) ||
            baseName.Contains("-uninstall", StringComparison.OrdinalIgnoreCase) ||
            baseName.Equals("uninst", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static readonly HashSet<string> SkipScoopPackages = new(StringComparer.OrdinalIgnoreCase)
    {
        "scoop", "scoop-completion", "cacert", "sudo", "dark", "dockercompletion"
    };

    private static readonly Regex SkipChocoPackageRegex = new(
        @"^(KB\d+|vcredist.*|dotnetfx.*|jre.*|javaruntime|chocolatey-.*\.extension|chocolatey)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<DockAppEntry> ScanAll(DockSettingsData settings)
    {
        _filterUninstallers = settings.FilterUninstallers;
        var results = new List<DockAppEntry>();
        var scoopItems = settings.ScanScoop ? ScanScoop() : new List<DockAppEntry>();
        var chocoItems = settings.ScanChocolatey ? ScanChocolatey(scoopItems) : new List<DockAppEntry>();

        if (settings.GroupBySource)
        {
            if (scoopItems.Count > 0)
            {
                var scoopDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop");
                var scoopExe = FindRepresentativeExe(scoopItems, "scoop", "everything", "7z");
                results.Add(new DockAppEntry
                {
                    Id = "GROUP:SCOOP",
                    Name = "Scoop Apps",
                    Description = $"{scoopItems.Count} packages",
                    WorkingDirectory = Directory.Exists(scoopDir) ? scoopDir : "",
                    PackageName = "Scoop",
                    Source = PackageSourceType.Scoop,
                    Icon = IconHelper.GetExecutableIcon(scoopExe) ?? IconHelper.GetFolderIcon(scoopDir),
                    Children = scoopItems.OrderByDescending(x => x.IsFolder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList()
                });
            }

            if (chocoItems.Count > 0)
            {
                var chocoDir = @"C:\ProgramData\chocolatey";
                var chocoExe = FindRepresentativeExe(chocoItems, "chocolateygui", "everything", "ffmpeg");
                results.Add(new DockAppEntry
                {
                    Id = "GROUP:CHOCO",
                    Name = "Chocolatey Apps",
                    Description = $"{chocoItems.Count} packages",
                    WorkingDirectory = Directory.Exists(chocoDir) ? chocoDir : "",
                    PackageName = "Chocolatey",
                    Source = PackageSourceType.Chocolatey,
                    Icon = IconHelper.GetExecutableIcon(chocoExe) ?? IconHelper.GetFolderIcon(chocoDir),
                    Children = chocoItems.OrderByDescending(x => x.IsFolder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList()
                });
            }
        }
        else
        {
            results.AddRange(scoopItems);
            results.AddRange(chocoItems);
        }

        foreach (var customDir in settings.CustomFolders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Directory.Exists(customDir))
            {
                var folderName = Path.GetFileName(customDir.TrimEnd('\\'));
                if (string.IsNullOrWhiteSpace(folderName)) folderName = customDir;
                var node = BuildFolderTree(folderName, customDir, PackageSourceType.CustomFolder, customDir);
                if (node != null)
                    results.Add(node);
            }
        }

        return settings.GroupBySource
            ? results
            : results.OrderByDescending(r => r.IsFolder).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? FindRepresentativeExe(List<DockAppEntry> entries, params string[] preferredNames)
    {
        foreach (var pref in preferredNames)
        {
            var match = entries.FirstOrDefault(e => !e.IsFolder &&
                (e.Name.Contains(pref, StringComparison.OrdinalIgnoreCase) ||
                 e.ExecutablePath.Contains(pref, StringComparison.OrdinalIgnoreCase)));
            if (match != null) return match.ExecutablePath;
        }
        return entries.FirstOrDefault(e => !e.IsFolder && !string.IsNullOrEmpty(e.ExecutablePath))?.ExecutablePath;
    }

    private static List<DockAppEntry> ScanScoop()
    {
        var list = new List<DockAppEntry>();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var scoopApps = Path.Combine(userProfile, "scoop", "apps");
        if (!Directory.Exists(scoopApps))
            return list;

        foreach (var pkgDir in Directory.GetDirectories(scoopApps))
        {
            var pkgName = Path.GetFileName(pkgDir);
            if (SkipScoopPackages.Contains(pkgName))
                continue;

            var currentDir = Path.Combine(pkgDir, "current");
            if (!Directory.Exists(currentDir))
                continue;

            var manifestPath = Path.Combine(currentDir, "manifest.json");
            var (description, shortcutItems, binItems) = ReadScoopManifest(manifestPath, currentDir, pkgName);

            // Detect multi-tool suites (e.g., NirLauncher, Sysinternals, UniExtract, PuTTY, BCU)
            if (IsMultiToolScoopPackage(pkgName, currentDir, shortcutItems, out var allExesCount))
            {
                var folderNode = BuildFolderTree(PrettifyName(pkgName), currentDir, PackageSourceType.Scoop, pkgName, description);
                if (folderNode != null)
                {
                    // If a single-app package like 'git' has 300+ internal mingw binaries, prefer its top-level shortcuts/bins
                    if (pkgName.Equals("git", StringComparison.OrdinalIgnoreCase) && shortcutItems.Count > 0)
                    {
                        list.Add(new DockAppEntry
                        {
                            Id = shortcutItems[0].ExecutablePath,
                            Name = "Git Bash",
                            Description = description,
                            ExecutablePath = shortcutItems[0].ExecutablePath,
                            Arguments = shortcutItems[0].Arguments,
                            WorkingDirectory = currentDir,
                            PackageName = pkgName,
                            Source = PackageSourceType.Scoop
                        });
                    }
                    else
                    {
                        list.Add(folderNode);
                    }
                }
                continue;
            }

            if (shortcutItems.Count == 1)
            {
                shortcutItems[0].Description = description;
                list.Add(shortcutItems[0]);
                continue;
            }

            if (shortcutItems.Count > 1)
            {
                list.Add(new DockAppEntry
                {
                    Id = "SCOOP_DIR:" + currentDir,
                    Name = PrettifyName(pkgName),
                    Description = description,
                    WorkingDirectory = currentDir,
                    PackageName = pkgName,
                    Source = PackageSourceType.Scoop,
                    Children = shortcutItems
                });
                continue;
            }

            if (binItems.Count == 1)
            {
                binItems[0].Description = description;
                list.Add(binItems[0]);
                continue;
            }

            if (binItems.Count > 1)
            {
                list.Add(new DockAppEntry
                {
                    Id = "SCOOP_DIR:" + currentDir,
                    Name = PrettifyName(pkgName),
                    Description = description,
                    WorkingDirectory = currentDir,
                    PackageName = pkgName,
                    Source = PackageSourceType.Scoop,
                    Children = binItems
                });
                continue;
            }

            // Fallback: pick top-level exe(s) in currentDir
            var topExes = SafeGetExes(currentDir, SearchOption.TopDirectoryOnly)
                .Where(f => !IsNoiseOrUninstallerExe(f, pkgName))
                .ToList();

            if (topExes.Count == 1)
            {
                list.Add(new DockAppEntry
                {
                    Id = topExes[0],
                    Name = PrettifyName(pkgName),
                    Description = description,
                    ExecutablePath = topExes[0],
                    WorkingDirectory = currentDir,
                    PackageName = pkgName,
                    Source = PackageSourceType.Scoop
                });
            }
            else if (topExes.Count > 1)
            {
                list.Add(new DockAppEntry
                {
                    Id = "SCOOP_DIR:" + currentDir,
                    Name = PrettifyName(pkgName),
                    Description = description,
                    WorkingDirectory = currentDir,
                    PackageName = pkgName,
                    Source = PackageSourceType.Scoop,
                    Children = topExes.Select(exe => new DockAppEntry
                    {
                        Id = exe,
                        Name = Path.GetFileNameWithoutExtension(exe),
                        ExecutablePath = exe,
                        WorkingDirectory = currentDir,
                        PackageName = pkgName,
                        Source = PackageSourceType.Scoop
                    }).ToList()
                });
            }
        }

        return list;
    }

    private static bool IsMultiToolScoopPackage(
        string pkgName,
        string currentDir,
        List<DockAppEntry> manifestShortcuts,
        out int exeCount)
    {
        exeCount = 0;
        if (pkgName.Equals("nirlauncher", StringComparison.OrdinalIgnoreCase) ||
            pkgName.Equals("sysinternals", StringComparison.OrdinalIgnoreCase) ||
            pkgName.Equals("putty", StringComparison.OrdinalIgnoreCase) ||
            pkgName.Equals("uniextract", StringComparison.OrdinalIgnoreCase) ||
            pkgName.Equals("uniextract2", StringComparison.OrdinalIgnoreCase) ||
            pkgName.Equals("bulk-crap-uninstaller", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (manifestShortcuts.Count >= 4)
            return true;

        return false;
    }

    private static (string Description, List<DockAppEntry> Shortcuts, List<DockAppEntry> Bins) ReadScoopManifest(
        string manifestPath, string currentDir, string pkgName)
    {
        string desc = string.Empty;
        var shortcuts = new List<DockAppEntry>();
        var bins = new List<DockAppEntry>();

        if (!File.Exists(manifestPath))
            return (desc, shortcuts, bins);

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = doc.RootElement;

            if (root.TryGetProperty("description", out var dProp) && dProp.ValueKind == JsonValueKind.String)
                desc = dProp.GetString() ?? string.Empty;

            if (root.TryGetProperty("shortcuts", out var scProp) && scProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in scProp.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Array || entry.GetArrayLength() < 2)
                        continue;

                    var targetRel = entry[0].GetString() ?? "";
                    var label = entry[1].GetString() ?? "";
                    var args = entry.GetArrayLength() >= 3 && entry[2].ValueKind == JsonValueKind.String
                        ? entry[2].GetString() ?? ""
                        : "";

                    var fullTarget = Path.GetFullPath(Path.Combine(currentDir, targetRel));
                    if (File.Exists(fullTarget) &&
                        fullTarget.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        !IsNoiseOrUninstallerExe(fullTarget, pkgName))
                    {
                        shortcuts.Add(new DockAppEntry
                        {
                            Id = fullTarget + "|" + args,
                            Name = string.IsNullOrWhiteSpace(label) ? Path.GetFileNameWithoutExtension(fullTarget) : label,
                            ExecutablePath = fullTarget,
                            Arguments = args,
                            WorkingDirectory = Path.GetDirectoryName(fullTarget) ?? currentDir,
                            PackageName = pkgName,
                            Source = PackageSourceType.Scoop
                        });
                    }
                }
            }

            if (root.TryGetProperty("bin", out var binProp))
            {
                var binPaths = new List<(string Rel, string Alias)>();
                if (binProp.ValueKind == JsonValueKind.String)
                {
                    binPaths.Add((binProp.GetString() ?? "", ""));
                }
                else if (binProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var b in binProp.EnumerateArray())
                    {
                        if (b.ValueKind == JsonValueKind.String)
                            binPaths.Add((b.GetString() ?? "", ""));
                        else if (b.ValueKind == JsonValueKind.Array && b.GetArrayLength() >= 1)
                        {
                            var rel = b[0].GetString() ?? "";
                            var alias = b.GetArrayLength() >= 2 && b[1].ValueKind == JsonValueKind.String ? b[1].GetString() ?? "" : "";
                            binPaths.Add((rel, alias));
                        }
                    }
                }

                foreach (var (rel, alias) in binPaths)
                {
                    if (!rel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    var fullBin = Path.GetFullPath(Path.Combine(currentDir, rel));
                    if (File.Exists(fullBin) && !IsNoiseOrUninstallerExe(fullBin, pkgName))
                    {
                        bins.Add(new DockAppEntry
                        {
                            Id = fullBin,
                            Name = !string.IsNullOrWhiteSpace(alias) ? alias : Path.GetFileNameWithoutExtension(fullBin),
                            ExecutablePath = fullBin,
                            WorkingDirectory = Path.GetDirectoryName(fullBin) ?? currentDir,
                            PackageName = pkgName,
                            Source = PackageSourceType.Scoop
                        });
                    }
                }
            }
        }
        catch { }

        return (desc, shortcuts, bins);
    }

    private static List<DockAppEntry> ScanChocolatey(List<DockAppEntry> existing)
    {
        var list = new List<DockAppEntry>();
        var seenExes = new HashSet<string>(
            existing.Where(e => !string.IsNullOrEmpty(e.ExecutablePath)).Select(e => e.ExecutablePath),
            StringComparer.OrdinalIgnoreCase);

        var chocoRoot = Environment.GetEnvironmentVariable("ChocolateyInstall");
        if (string.IsNullOrWhiteSpace(chocoRoot))
            chocoRoot = @"C:\ProgramData\chocolatey";

        var chocoBin = Path.Combine(chocoRoot, "bin");
        if (Directory.Exists(chocoBin))
        {
            foreach (var exe in SafeGetExes(chocoBin, SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileNameWithoutExtension(exe);
                if (name.Equals("choco", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("chocolateyguicli", StringComparison.OrdinalIgnoreCase) ||
                    IsNoiseOrUninstallerExe(exe))
                    continue;

                if (seenExes.Add(exe))
                {
                    list.Add(new DockAppEntry
                    {
                        Id = exe,
                        Name = PrettifyName(name),
                        ExecutablePath = exe,
                        WorkingDirectory = chocoBin,
                        PackageName = name,
                        Source = PackageSourceType.Chocolatey
                    });
                }
            }
        }

        var chocoLib = Path.Combine(chocoRoot, "lib");
        if (Directory.Exists(chocoLib))
        {
            foreach (var pkgDir in Directory.GetDirectories(chocoLib))
            {
                var pkgName = Path.GetFileName(pkgDir);
                if (SkipChocoPackageRegex.IsMatch(pkgName))
                    continue;

                var toolsDir = Path.Combine(pkgDir, "tools");
                if (!Directory.Exists(toolsDir))
                    continue;

                var exes = SafeGetExes(toolsDir, SearchOption.AllDirectories)
                    .Where(f => !IsNoiseOrUninstallerExe(f, pkgName))
                    .Where(f => !seenExes.Contains(f))
                    .ToList();

                if (exes.Count == 1)
                {
                    seenExes.Add(exes[0]);
                    list.Add(new DockAppEntry
                    {
                        Id = exes[0],
                        Name = PrettifyName(pkgName),
                        ExecutablePath = exes[0],
                        WorkingDirectory = Path.GetDirectoryName(exes[0]) ?? toolsDir,
                        PackageName = pkgName,
                        Source = PackageSourceType.Chocolatey
                    });
                }
                else if (exes.Count > 1 && exes.Count <= 40)
                {
                    var folder = BuildFolderTree(PrettifyName(pkgName), toolsDir, PackageSourceType.Chocolatey, pkgName);
                    if (folder != null)
                        list.Add(folder);
                }
            }
        }

        return list;
    }

    public static DockAppEntry? BuildFolderTree(
        string displayName,
        string rootDir,
        PackageSourceType source,
        string packageName,
        string description = "",
        int depth = 0)
    {
        if (depth > 4 || !Directory.Exists(rootDir))
            return null;

        var children = new List<DockAppEntry>();

        // 1. Subdirectories first (e.g., NirSoft, Sysinternals, x64)
        try
        {
            foreach (var subDir in Directory.GetDirectories(rootDir).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var subName = Path.GetFileName(subDir);
                if (subName.StartsWith(".") || subName.Equals("locale", StringComparison.OrdinalIgnoreCase) ||
                    subName.Equals("locales", StringComparison.OrdinalIgnoreCase) ||
                    subName.Equals("lang", StringComparison.OrdinalIgnoreCase))
                    continue;

                var childFolder = BuildFolderTree(subName, subDir, source, packageName, "", depth + 1);
                if (childFolder != null)
                    children.Add(childFolder);
            }
        }
        catch { }

        // 2. Executables in this directory
        foreach (var exe in SafeGetExes(rootDir, SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            if (IsNoiseOrUninstallerExe(exe, packageName))
                continue;

            children.Add(new DockAppEntry
            {
                Id = exe,
                Name = Path.GetFileNameWithoutExtension(exe),
                ExecutablePath = exe,
                WorkingDirectory = rootDir,
                PackageName = packageName,
                Source = source
            });
        }

        if (children.Count == 0)
            return null;

        // If filtering left only 1 real executable inside a subfolder/package, collapse to that single app directly
        if (children.Count == 1)
            return children[0];

        return new DockAppEntry
        {
            Id = "DIR:" + rootDir,
            Name = displayName,
            Description = description,
            WorkingDirectory = rootDir,
            PackageName = packageName,
            Source = source,
            Children = children
        };
    }

    private static IEnumerable<string> SafeGetExes(string dir, SearchOption opt)
    {
        try { return Directory.EnumerateFiles(dir, "*.exe", opt); }
        catch { return Enumerable.Empty<string>(); }
    }

    private static string PrettifyName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        return raw.Replace('-', ' ').Replace('_', ' ');
    }
}
