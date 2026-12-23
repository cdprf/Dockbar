using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PackageDockBar;

public partial class DockBarWindow : Window
{
    private AppBarHelper.AppBarRegistration? _appBar;
    private List<DockAppEntry> _allRootEntries = new();
    private FolderMenuWindow? _openFolderMenu;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly DispatcherTimer _rescanDebounce = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _autoHideTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _hoverOpenTimer = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private readonly DispatcherTimer _hoverCloseTimer = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private DockAppEntry? _pendingHoverFolder;
    private FrameworkElement? _pendingHoverAnchor;

    private bool _isDragging;
    private System.Windows.Point _dragStartScreen;
    private bool _isHiddenByAutoHide;
    private bool _forceExit;

    public DockBarWindow()
    {
        InitializeComponent();
        Loc.LanguageChanged += () => Dispatcher.Invoke(() =>
        {
            ApplyLocalization();
            RenderBarItems();
        });

        _rescanDebounce.Tick += async (_, _) =>
        {
            _rescanDebounce.Stop();
            await RescanPackagesAsync();
        };
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            if (DockSettings.Current.AutoHide && _openFolderMenu == null && !IsMouseOver)
                CollapseForAutoHide();
        };

        _hoverOpenTimer.Tick += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (_pendingHoverFolder != null && _pendingHoverAnchor != null && _pendingHoverAnchor.IsMouseOver)
                OpenFolderMenu(_pendingHoverFolder, _pendingHoverAnchor);
        };

        _hoverCloseTimer.Tick += (_, _) =>
        {
            _hoverCloseTimer.Stop();
            if (_openFolderMenu != null && !_openFolderMenu.IsPointerInside() && !IsMouseOver)
                _openFolderMenu.Close();
        };

        try
        {
            var iconUri = new Uri("pack://application:,,,/Assets/app.ico");
            var bmp = new BitmapImage(iconUri);
            Icon = bmp;
            ImgBrand.Source = bmp;
        }
        catch { }

        InitTrayIcon();
        ApplyLocalization();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _appBar = new AppBarHelper.AppBarRegistration(this);
        _appBar.Attach();

        ApplyDockSettingsToWindow();
        await RescanPackagesAsync();
        SetupWatchers();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_forceExit)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _appBar?.Dispose();
        foreach (var w in _watchers) w.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
    }

    private void ApplyLocalization()
    {
        DragGrip.ToolTip = Loc.T("TipDrag");
        BtnSearch.ToolTip = Loc.T("TipSearch");
        TglStick.ToolTip = Loc.T("TipStick");
        TglTopmost.ToolTip = Loc.T("TipTopmost");
        BtnMenu.ToolTip = Loc.T("TipSettings");
    }

    private void ApplyDockSettingsToWindow()
    {
        var s = DockSettings.Current;
        Topmost = s.AlwaysOnTop;
        TglTopmost.IsChecked = s.AlwaysOnTop;
        TglStick.IsChecked = s.StickAppBar;
        RootBorder.Opacity = Math.Clamp(s.BarOpacity, 0.45, 1.0);

        AppBarHelper.ApplyBackdrop(this, s.ThemeMode);
        if (s.ThemeMode.Equals("Light", StringComparison.OrdinalIgnoreCase))
        {
            RootBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 241, 245, 249));
            RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225));
        }
        else if (s.ThemeMode.Equals("Acrylic", StringComparison.OrdinalIgnoreCase))
        {
            RootBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(185, 15, 23, 42));
            RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 71, 85, 105));
        }
        else
        {
            RootBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(238, 15, 23, 42));
            RootBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(51, 65, 85));
        }

        bool vertical = s.Edge is DockEdge.Left or DockEdge.Right;
        DockPanel.SetDock(ControlsPanel, vertical ? Dock.Top : Dock.Left);
        ControlsPanel.Orientation = vertical ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal;
        ItemsPanel.Orientation = vertical ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal;

        SepControls.Width = vertical ? 24 : 1;
        SepControls.Height = vertical ? 1 : 22;
        SepControls.Margin = vertical ? new Thickness(0, 4, 0, 4) : new Thickness(4, 0, 4, 0);

        ItemsScroll.HorizontalScrollBarVisibility = vertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        ItemsScroll.VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

        RootBorder.CornerRadius = s.Edge == DockEdge.Floating ? new CornerRadius(10) : new CornerRadius(0);

        int thickness = CalculateBarThickness(s, vertical);
        if (s.Edge == DockEdge.Floating)
        {
            _appBar?.Apply(DockEdge.Floating, thickness, false, false);
            Left = s.FloatingLeft;
            Top = s.FloatingTop;
            Width = 760;
            Height = thickness;
        }
        else
        {
            _appBar?.Apply(s.Edge, thickness, s.StickAppBar, s.AutoHide);
        }

        if (s.AutoHide && s.Edge != DockEdge.Floating)
            _autoHideTimer.Start();
    }

    private static int CalculateBarThickness(DockSettingsData s, bool vertical)
    {
        if (vertical)
            return s.ShowLabels ? Math.Max(118, s.IconSize + 92) : s.IconSize + 24;
        return s.IconSize + 22;
    }

    private async Task RescanPackagesAsync()
    {
        var s = DockSettings.Current;
        var entries = await Task.Run(() => PackageScanner.ScanAll(s));
        _allRootEntries = entries;
        RenderBarItems();
    }

    private void RenderBarItems()
    {
        ItemsPanel.Children.Clear();
        var s = DockSettings.Current;
        bool vertical = s.Edge is DockEdge.Left or DockEdge.Right;
        var hidden = new HashSet<string>(s.HiddenItems, StringComparer.OrdinalIgnoreCase);
        var allFlat = FlattenAllWithFolders(_allRootEntries).ToList();

        // 0. Optional Recent Apps Folder Icon
        if (s.ShowRecentsMenu && s.RecentExecutables.Count > 0)
        {
            var recentChildren = new List<DockAppEntry>();
            foreach (var recPath in s.RecentExecutables)
            {
                var m = allFlat.FirstOrDefault(x => !x.IsFolder && x.ExecutablePath.Equals(recPath, StringComparison.OrdinalIgnoreCase));
                if (m != null) recentChildren.Add(m);
            }
            if (recentChildren.Count > 0)
            {
                var recFolder = new DockAppEntry
                {
                    Id = "GROUP:RECENTS",
                    Name = Loc.T("RecentsTitle"),
                    PackageName = "Recent",
                    Source = PackageSourceType.CustomFolder,
                    Icon = IconHelper.GetExecutableIcon(recentChildren[0].ExecutablePath),
                    Children = recentChildren
                };
                ItemsPanel.Children.Add(CreateAppButton(recFolder, vertical, isPinnedBadge: false));
            }
        }

        // 1. Pinned executables + Promoted folders first
        var promotedItems = new List<DockAppEntry>();

        foreach (var pinPath in s.PinnedExecutables)
        {
            var match = allFlat.FirstOrDefault(x => !x.IsFolder && x.ExecutablePath.Equals(pinPath, StringComparison.OrdinalIgnoreCase));
            if (match != null && !hidden.Contains(match.Id))
            {
                match.IsPinned = true;
                promotedItems.Add(match);
            }
        }

        foreach (var folderId in s.PromotedFolders)
        {
            var match = allFlat.FirstOrDefault(x => x.IsFolder &&
                (x.Id.Equals(folderId, StringComparison.OrdinalIgnoreCase) ||
                 x.WorkingDirectory.Equals(folderId, StringComparison.OrdinalIgnoreCase)));
            if (match != null && !hidden.Contains(match.Id) && !promotedItems.Any(p => p.Id.Equals(match.Id, StringComparison.OrdinalIgnoreCase)))
            {
                promotedItems.Add(match);
            }
        }

        foreach (var p in promotedItems)
            ItemsPanel.Children.Add(CreateAppButton(p, vertical, isPinnedBadge: true));

        if (promotedItems.Count > 0)
        {
            ItemsPanel.Children.Add(new Border
            {
                Width = vertical ? 24 : 1,
                Height = vertical ? 1 : 22,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(71, 85, 105)),
                Margin = vertical ? new Thickness(0, 4, 0, 4) : new Thickness(4, 0, 4, 0)
            });
        }

        // 2. Top-level packages & multi-tool folders
        foreach (var entry in _allRootEntries)
        {
            if (hidden.Contains(entry.Id))
                continue;
            ItemsPanel.Children.Add(CreateAppButton(entry, vertical, isPinnedBadge: false));
        }
    }

    private System.Windows.Controls.Button CreateAppButton(DockAppEntry entry, bool vertical, bool isPinnedBadge)
    {
        var s = DockSettings.Current;
        if (s.CustomIcons.TryGetValue(entry.Id, out var customIcoPath))
        {
            var customImg = IconHelper.LoadCustomIcon(customIcoPath);
            if (customImg != null) entry.Icon = customImg;
        }
        entry.Icon ??= entry.IsFolder
            ? IconHelper.GetFolderIcon(entry.WorkingDirectory)
            : IconHelper.GetExecutableIcon(entry.ExecutablePath);

        var content = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        var imgGrid = new Grid
        {
            Width = s.IconSize,
            Height = s.IconSize,
            VerticalAlignment = VerticalAlignment.Center
        };

        var img = new System.Windows.Controls.Image
        {
            Source = entry.Icon,
            Width = s.IconSize,
            Height = s.IconSize,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        imgGrid.Children.Add(img);

        if (entry.IsFolder && !s.ShowLabels)
        {
            // Crisp corner indicator dot for folder/group icons in icon-only mode
            imgGrid.Children.Add(new Border
            {
                Width = 9,
                Height = 9,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 23, 42)),
                BorderThickness = new Thickness(1.5),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -1, -1)
            });
        }

        if (isPinnedBadge && !s.ShowLabels)
        {
            imgGrid.Children.Add(new Border
            {
                Width = 10,
                Height = 2.5,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, -3)
            });
        }

        content.Children.Add(imgGrid);

        if (s.ShowLabels)
        {
            content.Children.Add(new TextBlock
            {
                Text = entry.Name,
                Foreground = System.Windows.Media.Brushes.WhiteSmoke,
                FontSize = 12,
                FontWeight = entry.IsFolder ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, entry.IsFolder ? 3 : 0, 0),
                MaxWidth = vertical ? 78 : 120,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }

        if (entry.IsFolder)
        {
            content.Children.Add(new TextBlock
            {
                Text = vertical ? "›" : "▾",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(148, 163, 184)),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 0, 0)
            });
        }

        var btn = new System.Windows.Controls.Button
        {
            Style = (Style)FindResource("DockIconButton"),
            Content = content,
            ToolTip = entry.TooltipText,
            Padding = s.ShowLabels ? new Thickness(6, 4, 6, 4) : new Thickness(7, 5, 7, 5),
            HorizontalContentAlignment = vertical ? System.Windows.HorizontalAlignment.Left : System.Windows.HorizontalAlignment.Center,
            Background = isPinnedBadge ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(45, 56, 189, 248)) : System.Windows.Media.Brushes.Transparent
        };

        btn.Click += (_, _) =>
        {
            _hoverOpenTimer.Stop();
            if (entry.IsFolder)
                OpenFolderMenu(entry, btn);
            else
                LaunchEntry(entry);
        };

        // Enable drag-and-drop reordering for pinned executables
        if (isPinnedBadge && !entry.IsFolder && !s.LockBar)
        {
            System.Windows.Point dragStart = default;
            btn.AllowDrop = true;
            btn.Tag = entry;
            btn.PreviewMouseLeftButtonDown += (_, e) => dragStart = e.GetPosition(btn);
            btn.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    var diff = e.GetPosition(btn) - dragStart;
                    if (Math.Abs(diff.X) > 8 || Math.Abs(diff.Y) > 8)
                        DragDrop.DoDragDrop(btn, entry.ExecutablePath, System.Windows.DragDropEffects.Move);
                }
            };
            btn.Drop += (_, e) =>
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.StringFormat))
                {
                    var srcExe = e.Data.GetData(System.Windows.DataFormats.StringFormat) as string;
                    if (!string.IsNullOrEmpty(srcExe) && !srcExe.Equals(entry.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    {
                        var pins = DockSettings.Current.PinnedExecutables;
                        int srcIdx = pins.FindIndex(p => p.Equals(srcExe, StringComparison.OrdinalIgnoreCase));
                        int dstIdx = pins.FindIndex(p => p.Equals(entry.ExecutablePath, StringComparison.OrdinalIgnoreCase));
                        if (srcIdx >= 0 && dstIdx >= 0)
                        {
                            var moved = pins[srcIdx];
                            pins.RemoveAt(srcIdx);
                            pins.Insert(dstIdx, moved);
                            DockSettings.Save();
                            RenderBarItems();
                        }
                    }
                }
            };
        }

        if (entry.IsFolder)
        {
            btn.MouseEnter += (_, _) =>
            {
                if (!DockSettings.Current.HoverOpenMenus) return;
                _hoverCloseTimer.Stop();
                if (_openFolderMenu != null && _openFolderMenu.RootId == entry.Id)
                    return;
                _pendingHoverFolder = entry;
                _pendingHoverAnchor = btn;
                _hoverOpenTimer.Stop();
                _hoverOpenTimer.Start();
            };

            btn.MouseLeave += (_, _) =>
            {
                _hoverOpenTimer.Stop();
                if (DockSettings.Current.HoverOpenMenus && _openFolderMenu != null)
                {
                    _hoverCloseTimer.Stop();
                    _hoverCloseTimer.Start();
                }
            };
        }

        btn.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            var cm = BuildItemContextMenu(entry);
            cm.PlacementTarget = btn;
            cm.IsOpen = true;
        };

        return btn;
    }

    private void OpenFolderMenu(DockAppEntry folder, FrameworkElement anchor)
    {
        if (_openFolderMenu != null && _openFolderMenu.RootId == folder.Id)
            return;
        _openFolderMenu?.Close();
        _openFolderMenu = new FolderMenuWindow(folder, (entry, asAdmin) => LaunchEntry(entry, asAdmin), TogglePin, BuildItemContextMenu);
        _openFolderMenu.MouseEnter += (_, _) => _hoverCloseTimer.Stop();
        _openFolderMenu.MouseLeave += (_, _) =>
        {
            if (DockSettings.Current.HoverOpenMenus)
            {
                _hoverCloseTimer.Stop();
                _hoverCloseTimer.Start();
            }
        };
        _openFolderMenu.Closed += (_, _) => _openFolderMenu = null;
        _openFolderMenu.PositionNear(anchor, DockSettings.Current.Edge);
        _openFolderMenu.Show();
        _openFolderMenu.Activate();
    }

    private void TogglePin(DockAppEntry entry)
    {
        if (entry.IsFolder || string.IsNullOrWhiteSpace(entry.ExecutablePath)) return;
        bool isPinned = DockSettings.Current.PinnedExecutables.Contains(entry.ExecutablePath, StringComparer.OrdinalIgnoreCase);
        if (isPinned)
            DockSettings.Current.PinnedExecutables.RemoveAll(p => p.Equals(entry.ExecutablePath, StringComparison.OrdinalIgnoreCase));
        else
            DockSettings.Current.PinnedExecutables.Add(entry.ExecutablePath);
        DockSettings.Save();
        RenderBarItems();
    }

    private void LaunchEntry(DockAppEntry entry, bool asAdmin = false)
    {
        try
        {
            StartupService.LaunchApp(entry, asAdmin);
            if (!entry.IsFolder && !string.IsNullOrWhiteSpace(entry.ExecutablePath))
            {
                var rec = DockSettings.Current.RecentExecutables;
                rec.RemoveAll(r => r.Equals(entry.ExecutablePath, StringComparison.OrdinalIgnoreCase));
                rec.Insert(0, entry.ExecutablePath);
                if (rec.Count > 8) rec.RemoveRange(8, rec.Count - 8);
                DockSettings.Save();
                if (DockSettings.Current.ShowRecentsMenu) RenderBarItems();
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Loc.F("LaunchFailed", entry.Name, ex.Message), Loc.T("AppTitle"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private ContextMenu BuildItemContextMenu(DockAppEntry entry)
    {
        var cm = new ContextMenu();

        if (!entry.IsFolder)
        {
            var run = new MenuItem { Header = Loc.T("CtxRun") };
            run.Click += (_, _) => LaunchEntry(entry);
            cm.Items.Add(run);

            var runAdmin = new MenuItem { Header = Loc.T("CtxRunAdmin") };
            runAdmin.Click += (_, _) => LaunchEntry(entry, asAdmin: true);
            cm.Items.Add(runAdmin);
            cm.Items.Add(new Separator());
        }

        var exp = new MenuItem { Header = Loc.T("CtxOpenFolder") };
        exp.Click += (_, _) => StartupService.OpenInExplorer(entry);
        cm.Items.Add(exp);

        var term = new MenuItem { Header = Loc.T("CtxOpenTerminal") };
        term.Click += (_, _) => StartupService.OpenInTerminal(entry);
        cm.Items.Add(term);

        if (!entry.IsFolder && !string.IsNullOrWhiteSpace(entry.ExecutablePath))
        {
            cm.Items.Add(new Separator());
            bool isPinned = DockSettings.Current.PinnedExecutables.Contains(entry.ExecutablePath, StringComparer.OrdinalIgnoreCase);
            var pinItem = new MenuItem { Header = isPinned ? Loc.T("CtxUnpin") : Loc.T("CtxPin") };
            pinItem.Click += (_, _) =>
            {
                if (isPinned)
                    DockSettings.Current.PinnedExecutables.RemoveAll(p => p.Equals(entry.ExecutablePath, StringComparison.OrdinalIgnoreCase));
                else
                    DockSettings.Current.PinnedExecutables.Add(entry.ExecutablePath);
                DockSettings.Save();
                RenderBarItems();
            };
            cm.Items.Add(pinItem);
        }
        else if (entry.IsFolder && !entry.Id.StartsWith("GROUP:", StringComparison.OrdinalIgnoreCase))
        {
            cm.Items.Add(new Separator());
            bool isPromoted = DockSettings.Current.PromotedFolders.Contains(entry.Id, StringComparer.OrdinalIgnoreCase);
            var promItem = new MenuItem { Header = isPromoted ? Loc.T("CtxUnpromoteFolder") : Loc.T("CtxPromoteFolder") };
            promItem.Click += (_, _) =>
            {
                if (isPromoted)
                    DockSettings.Current.PromotedFolders.RemoveAll(p => p.Equals(entry.Id, StringComparison.OrdinalIgnoreCase));
                else
                    DockSettings.Current.PromotedFolders.Add(entry.Id);
                DockSettings.Save();
                RenderBarItems();
            };
            cm.Items.Add(promItem);
        }

        var hideItem = new MenuItem { Header = Loc.T("CtxHide") };
        hideItem.Click += (_, _) =>
        {
            if (!DockSettings.Current.HiddenItems.Contains(entry.Id, StringComparer.OrdinalIgnoreCase))
                DockSettings.Current.HiddenItems.Add(entry.Id);
            DockSettings.Save();
            RenderBarItems();
        };
        cm.Items.Add(hideItem);

        cm.Items.Add(new Separator());
        var customIco = new MenuItem { Header = Loc.T("CtxCustomIcon") };
        customIco.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc.T("DlgSelectIcon"),
                Filter = "Icons & Images|*.ico;*.png;*.exe|All Files|*.*"
            };
            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FileName))
            {
                DockSettings.Current.CustomIcons[entry.Id] = dlg.FileName;
                entry.Icon = IconHelper.LoadCustomIcon(dlg.FileName);
                DockSettings.Save();
                RenderBarItems();
            }
        };
        cm.Items.Add(customIco);

        if (DockSettings.Current.CustomIcons.ContainsKey(entry.Id))
        {
            var resetIco = new MenuItem { Header = Loc.T("CtxResetIcon") };
            resetIco.Click += (_, _) =>
            {
                DockSettings.Current.CustomIcons.Remove(entry.Id);
                entry.Icon = null;
                DockSettings.Save();
                RenderBarItems();
            };
            cm.Items.Add(resetIco);
        }

        return cm;
    }

    private ContextMenu BuildBarContextMenu()
    {
        var s = DockSettings.Current;
        var cm = new ContextMenu();

        var edgeMenu = new MenuItem { Header = Loc.T("MenuDockEdge") };
        foreach (var (edge, key) in new[]
        {
            (DockEdge.Top, "EdgeTop"),
            (DockEdge.Bottom, "EdgeBottom"),
            (DockEdge.Left, "EdgeLeft"),
            (DockEdge.Right, "EdgeRight"),
            (DockEdge.Floating, "EdgeFloating")
        })
        {
            var mi = new MenuItem { Header = Loc.T(key), IsCheckable = true, IsChecked = s.Edge == edge };
            mi.Click += (_, _) =>
            {
                s.Edge = edge;
                DockSettings.Save();
                ApplyDockSettingsToWindow();
                RenderBarItems();
            };
            edgeMenu.Items.Add(mi);
        }
        cm.Items.Add(edgeMenu);

        var stick = new MenuItem { Header = Loc.T("MenuStick"), IsCheckable = true, IsChecked = s.StickAppBar };
        stick.Click += (_, _) =>
        {
            s.StickAppBar = !s.StickAppBar;
            DockSettings.Save();
            ApplyDockSettingsToWindow();
        };
        cm.Items.Add(stick);

        var top = new MenuItem { Header = Loc.T("MenuTopmost"), IsCheckable = true, IsChecked = s.AlwaysOnTop };
        top.Click += (_, _) =>
        {
            s.AlwaysOnTop = !s.AlwaysOnTop;
            DockSettings.Save();
            ApplyDockSettingsToWindow();
        };
        cm.Items.Add(top);

        var ah = new MenuItem { Header = Loc.T("MenuAutoHide"), IsCheckable = true, IsChecked = s.AutoHide };
        ah.Click += (_, _) =>
        {
            s.AutoHide = !s.AutoHide;
            DockSettings.Save();
            ApplyDockSettingsToWindow();
        };
        cm.Items.Add(ah);

        var lck = new MenuItem { Header = Loc.T("MenuLock"), IsCheckable = true, IsChecked = s.LockBar };
        lck.Click += (_, _) => { s.LockBar = !s.LockBar; DockSettings.Save(); };
        cm.Items.Add(lck);

        var lbl = new MenuItem { Header = Loc.T("MenuShowLabels"), IsCheckable = true, IsChecked = s.ShowLabels };
        lbl.Click += (_, _) =>
        {
            s.ShowLabels = !s.ShowLabels;
            DockSettings.Save();
            ApplyDockSettingsToWindow();
            RenderBarItems();
        };
        cm.Items.Add(lbl);

        var grp = new MenuItem { Header = Loc.T("MenuGroupBySource"), IsCheckable = true, IsChecked = s.GroupBySource };
        grp.Click += async (_, _) =>
        {
            s.GroupBySource = !s.GroupBySource;
            DockSettings.Save();
            await RescanPackagesAsync();
        };
        cm.Items.Add(grp);

        var hov = new MenuItem { Header = Loc.T("MenuHoverOpen"), IsCheckable = true, IsChecked = s.HoverOpenMenus };
        hov.Click += (_, _) => { s.HoverOpenMenus = !s.HoverOpenMenus; DockSettings.Save(); };
        cm.Items.Add(hov);

        var rec = new MenuItem { Header = Loc.T("MenuShowRecents"), IsCheckable = true, IsChecked = s.ShowRecentsMenu };
        rec.Click += (_, _) => { s.ShowRecentsMenu = !s.ShowRecentsMenu; DockSettings.Save(); RenderBarItems(); };
        cm.Items.Add(rec);

        var themeMenu = new MenuItem { Header = Loc.T("MenuTheme") };
        foreach (var (mode, key) in new[] { ("Acrylic", "ThemeAcrylic"), ("Dark", "ThemeDark"), ("Light", "ThemeLight") })
        {
            var mi = new MenuItem { Header = Loc.T(key), IsCheckable = true, IsChecked = s.ThemeMode.Equals(mode, StringComparison.OrdinalIgnoreCase) };
            mi.Click += (_, _) =>
            {
                s.ThemeMode = mode;
                DockSettings.Save();
                ApplyDockSettingsToWindow();
            };
            themeMenu.Items.Add(mi);
        }
        cm.Items.Add(themeMenu);

        var sizeMenu = new MenuItem { Header = Loc.T("MenuIconSize") };
        foreach (var (sz, key) in new[] { (18, "SizeSmall"), (24, "SizeMedium"), (32, "SizeLarge") })
        {
            var mi = new MenuItem { Header = Loc.T(key), IsCheckable = true, IsChecked = s.IconSize == sz };
            mi.Click += (_, _) =>
            {
                s.IconSize = sz;
                DockSettings.Save();
                ApplyDockSettingsToWindow();
                RenderBarItems();
            };
            sizeMenu.Items.Add(mi);
        }
        cm.Items.Add(sizeMenu);

        cm.Items.Add(new Separator());

        var refresh = new MenuItem { Header = Loc.T("MenuRefresh") };
        refresh.Click += async (_, _) => await RescanPackagesAsync();
        cm.Items.Add(refresh);

        var settings = new MenuItem { Header = Loc.T("MenuSettings") };
        settings.Click += async (_, _) => await OpenSettingsAsync();
        cm.Items.Add(settings);

        var autoStart = new MenuItem { Header = Loc.T("MenuAutoStart"), IsCheckable = true, IsChecked = StartupService.IsAutoStartEnabled() };
        autoStart.Click += (_, _) => StartupService.SetAutoStart(!StartupService.IsAutoStartEnabled());
        cm.Items.Add(autoStart);

        var lang = new MenuItem { Header = Loc.T("MenuLang") };
        lang.Click += (_, _) => Loc.ToggleLanguage();
        cm.Items.Add(lang);

        cm.Items.Add(new Separator());

        var exit = new MenuItem { Header = Loc.T("MenuExit") };
        exit.Click += (_, _) => { _forceExit = true; Close(); };
        cm.Items.Add(exit);

        return cm;
    }

    private async Task OpenSettingsAsync()
    {
        var dlg = new SettingsWindow();
        if (dlg.ShowDialog() == true)
        {
            ApplyDockSettingsToWindow();
            await RescanPackagesAsync();
        }
    }

    private void OpenQuickSearch()
    {
        var searchWin = new QuickSearchWindow(_allRootEntries, e => LaunchEntry(e));
        searchWin.Show();
        searchWin.Activate();
    }

    // --- DRAG TO ANY SCREEN EDGE OR FLOATING ---

    private void DragGrip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DockSettings.Current.LockBar) return;
        _isDragging = true;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        DragGrip.CaptureMouse();
    }

    private void DragGrip_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) return;
        if (DockSettings.Current.Edge == DockEdge.Floating)
        {
            var cur = PointToScreen(e.GetPosition(this));
            var dpi = VisualTreeHelper.GetDpi(this);
            Left += (cur.X - _dragStartScreen.X) / dpi.DpiScaleX;
            Top += (cur.Y - _dragStartScreen.Y) / dpi.DpiScaleY;
            _dragStartScreen = cur;
        }
    }

    private void DragGrip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        DragGrip.ReleaseMouseCapture();

        var curPx = PointToScreen(e.GetPosition(this));
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)curPx.X, (int)curPx.Y));
        var b = screen.Bounds;
        const int snapPx = 65;

        DockEdge newEdge = DockEdge.Floating;
        if (curPx.Y - b.Top <= snapPx) newEdge = DockEdge.Top;
        else if (b.Bottom - curPx.Y <= snapPx) newEdge = DockEdge.Bottom;
        else if (curPx.X - b.Left <= snapPx) newEdge = DockEdge.Left;
        else if (b.Right - curPx.X <= snapPx) newEdge = DockEdge.Right;

        var s = DockSettings.Current;
        if (newEdge == DockEdge.Floating)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            s.FloatingLeft = Math.Max(b.Left / dpi.DpiScaleX, (curPx.X / dpi.DpiScaleX) - 60);
            s.FloatingTop = Math.Max(b.Top / dpi.DpiScaleY, (curPx.Y / dpi.DpiScaleY) - 20);
        }

        if (s.Edge != newEdge || newEdge == DockEdge.Floating)
        {
            s.Edge = newEdge;
            DockSettings.Save();
            ApplyDockSettingsToWindow();
            RenderBarItems();
        }
    }

    // --- AUTO-HIDE ---

    private void CollapseForAutoHide()
    {
        var s = DockSettings.Current;
        if (!s.AutoHide || s.Edge == DockEdge.Floating || _isHiddenByAutoHide) return;
        _isHiddenByAutoHide = true;

        var screen = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        var dpi = VisualTreeHelper.GetDpi(this);
        var b = screen.Bounds;
        const double stripDip = 4;

        switch (s.Edge)
        {
            case DockEdge.Top:
                Top = b.Top / dpi.DpiScaleY;
                Height = stripDip;
                break;
            case DockEdge.Bottom:
                Top = (b.Bottom / dpi.DpiScaleY) - stripDip;
                Height = stripDip;
                break;
            case DockEdge.Left:
                Left = b.Left / dpi.DpiScaleX;
                Width = stripDip;
                break;
            case DockEdge.Right:
                Left = (b.Right / dpi.DpiScaleX) - stripDip;
                Width = stripDip;
                break;
        }
    }

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _autoHideTimer.Stop();
        if (_isHiddenByAutoHide)
        {
            _isHiddenByAutoHide = false;
            ApplyDockSettingsToWindow();
        }
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (DockSettings.Current.AutoHide && DockSettings.Current.Edge != DockEdge.Floating && _openFolderMenu == null)
            _autoHideTimer.Start();
    }

    // --- CONTROLS & EVENTS ---

    private void BtnSearch_Click(object sender, RoutedEventArgs e) => OpenQuickSearch();

    private void TglStick_Click(object sender, RoutedEventArgs e)
    {
        DockSettings.Current.StickAppBar = TglStick.IsChecked == true;
        DockSettings.Save();
        ApplyDockSettingsToWindow();
    }

    private void TglTopmost_Click(object sender, RoutedEventArgs e)
    {
        DockSettings.Current.AlwaysOnTop = TglTopmost.IsChecked == true;
        DockSettings.Save();
        ApplyDockSettingsToWindow();
    }

    private void BtnMenu_Click(object sender, RoutedEventArgs e)
    {
        var cm = BuildBarContextMenu();
        cm.PlacementTarget = BtnMenu;
        cm.IsOpen = true;
    }

    private void RootBorder_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var cm = BuildBarContextMenu();
        cm.PlacementTarget = RootBorder;
        cm.IsOpen = true;
    }

    private void ItemsScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        bool vertical = DockSettings.Current.Edge is DockEdge.Left or DockEdge.Right;
        if (!vertical)
        {
            ItemsScroll.ScrollToHorizontalOffset(ItemsScroll.HorizontalOffset - e.Delta);
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Space && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            OpenQuickSearch();
            e.Handled = true;
        }
    }

    private void InitTrayIcon()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        var showItem = new System.Windows.Forms.ToolStripMenuItem(Loc.T("TrayShow"));
        showItem.Click += (_, _) => Dispatcher.Invoke(() => { Show(); Activate(); });
        var exitItem = new System.Windows.Forms.ToolStripMenuItem(Loc.T("MenuExit"));
        exitItem.Click += (_, _) => Dispatcher.Invoke(() => { _forceExit = true; Close(); });
        menu.Items.Add(showItem);
        menu.Items.Add(exitItem);

        System.Drawing.Icon trayIco = System.Drawing.SystemIcons.Application;
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (streamInfo != null) trayIco = new System.Drawing.Icon(streamInfo.Stream);
        }
        catch { }

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = trayIco,
            Visible = true,
            Text = "PackageDockBar",
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(() => { Show(); Activate(); });
    }

    private void SetupWatchers()
    {
        var watchDirs = new List<string>();
        var scoopApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "apps");
        if (Directory.Exists(scoopApps)) watchDirs.Add(scoopApps);

        var chocoBin = @"C:\ProgramData\chocolatey\bin";
        if (Directory.Exists(chocoBin)) watchDirs.Add(chocoBin);

        foreach (var dir in watchDirs)
        {
            try
            {
                var fsw = new FileSystemWatcher(dir)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName
                };
                fsw.Created += (_, _) => Dispatcher.Invoke(() => { _rescanDebounce.Stop(); _rescanDebounce.Start(); });
                fsw.Deleted += (_, _) => Dispatcher.Invoke(() => { _rescanDebounce.Stop(); _rescanDebounce.Start(); });
                fsw.Renamed += (_, _) => Dispatcher.Invoke(() => { _rescanDebounce.Stop(); _rescanDebounce.Start(); });
                fsw.EnableRaisingEvents = true;
                _watchers.Add(fsw);
            }
            catch { }
        }
    }

    private static IEnumerable<DockAppEntry> FlattenAllWithFolders(IEnumerable<DockAppEntry> entries)
    {
        foreach (var e in entries)
        {
            yield return e;
            if (e.IsFolder)
            {
                foreach (var c in FlattenAllWithFolders(e.Children))
                    yield return c;
            }
        }
    }
}
