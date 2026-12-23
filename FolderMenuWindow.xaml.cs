using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PackageDockBar;

public partial class FolderMenuWindow : Window
{
    private readonly Stack<DockAppEntry> _navStack = new();
    private readonly Action<DockAppEntry, bool> _onLaunch;
    private readonly Action<DockAppEntry> _onTogglePin;
    private readonly Func<DockAppEntry, ContextMenu> _buildContextMenu;
    private bool _suppressDeactivate;
    public string RootId { get; }

    public FolderMenuWindow(
        DockAppEntry rootFolder,
        Action<DockAppEntry, bool> onLaunch,
        Action<DockAppEntry> onTogglePin,
        Func<DockAppEntry, ContextMenu> buildContextMenu)
    {
        InitializeComponent();
        RootId = rootFolder.Id;
        _onLaunch = onLaunch;
        _onTogglePin = onTogglePin;
        _buildContextMenu = buildContextMenu;
        TxtFilterHint.Text = Loc.T("SubmenuSearchHint");

        _navStack.Push(rootFolder);
        RenderCurrentFolder();

        Loaded += (_, _) => TxtFilter.Focus();
    }

    public void PositionNear(FrameworkElement anchor, DockEdge edge)
    {
        var topLeft = anchor.PointToScreen(new System.Windows.Point(0, 0));
        var dpi = VisualTreeHelper.GetDpi(anchor);
        double ax = topLeft.X / dpi.DpiScaleX;
        double ay = topLeft.Y / dpi.DpiScaleY;
        double aw = anchor.ActualWidth;
        double ah = anchor.ActualHeight;

        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)topLeft.X, (int)topLeft.Y));
        double swLeft = screen.WorkingArea.Left / dpi.DpiScaleX;
        double swTop = screen.WorkingArea.Top / dpi.DpiScaleY;
        double swRight = screen.WorkingArea.Right / dpi.DpiScaleX;
        double swBottom = screen.WorkingArea.Bottom / dpi.DpiScaleY;

        double menuW = Width;
        double menuH = 440;

        double x = ax;
        double y = ay + ah + 4;

        switch (edge)
        {
            case DockEdge.Bottom:
                y = Math.Max(swTop, ay - menuH - 4);
                break;
            case DockEdge.Left:
                x = ax + aw + 4;
                y = ay;
                break;
            case DockEdge.Right:
                x = Math.Max(swLeft, ax - menuW - 4);
                y = ay;
                break;
        }

        if (x + menuW > swRight) x = Math.Max(swLeft, swRight - menuW - 6);
        if (y + menuH > swBottom) y = Math.Max(swTop, swBottom - menuH - 6);

        Left = x;
        Top = y;
    }

    private void RenderCurrentFolder()
    {
        var current = _navStack.Peek();
        TxtTitle.Text = current.Name;
        BtnBack.Visibility = _navStack.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var current = _navStack.Peek();
        var query = (TxtFilter.Text ?? "").Trim();

        IEnumerable<DockAppEntry> source;
        if (string.IsNullOrEmpty(query))
        {
            source = current.Children;
        }
        else
        {
            // Recursive search inside this multi-tool package when typing
            source = Flatten(current)
                .Where(e => e.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            e.ExecutablePath.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var rows = source.Select(entry =>
        {
            entry.Icon ??= entry.IsFolder
                ? IconHelper.GetFolderIcon(entry.WorkingDirectory)
                : IconHelper.GetExecutableIcon(entry.ExecutablePath);

            return new SubmenuRow
            {
                Entry = entry,
                Name = entry.Name,
                Icon = entry.Icon,
                RightGlyph = entry.IsFolder ? "›" : "",
                ActionVisibility = entry.IsFolder ? Visibility.Collapsed : Visibility.Visible,
                PinTip = Loc.T("QuickPinTip"),
                AdminTip = Loc.T("QuickAdminTip"),
                SubText = entry.IsFolder
                    ? Loc.F("ToolsCount", entry.TotalExecutableCount)
                    : (string.IsNullOrEmpty(query) ? "" : entry.WorkingDirectory)
            };
        }).ToList();

        LstItems.ItemsSource = rows;
        TxtCount.Text = rows.Count.ToString();
    }

    private static IEnumerable<DockAppEntry> Flatten(DockAppEntry folder)
    {
        foreach (var c in folder.Children)
        {
            if (c.IsFolder)
            {
                foreach (var nested in Flatten(c))
                    yield return nested;
            }
            else
            {
                yield return c;
            }
        }
    }

    private void TxtFilter_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void BtnBack_Click(object sender, RoutedEventArgs e)
    {
        if (_navStack.Count > 1)
        {
            _navStack.Pop();
            TxtFilter.Text = "";
            RenderCurrentFolder();
        }
    }

    private void LstItems_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (LstItems.SelectedItem is not SubmenuRow row) return;
        ActivateRow(row);
    }

    private void LstItems_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (LstItems.SelectedItem is SubmenuRow row)
            ActivateRow(row);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (LstItems.SelectedItem is SubmenuRow row)
        {
            _suppressDeactivate = true;
            var cm = _buildContextMenu(row.Entry);
            cm.Closed += (_, _) => _suppressDeactivate = false;
            cm.IsOpen = true;
        }
    }

    private void ActivateRow(SubmenuRow row)
    {
        if (row.Entry.IsFolder)
        {
            _navStack.Push(row.Entry);
            TxtFilter.Text = "";
            RenderCurrentFolder();
        }
        else
        {
            Close();
            _onLaunch(row.Entry, false);
        }
    }

    private void BtnQuickPin_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.Tag is DockAppEntry entry)
            _onTogglePin(entry);
    }

    private void BtnQuickAdmin_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.Tag is DockAppEntry entry)
        {
            Close();
            _onLaunch(entry, true);
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(TxtFilter.Text))
                TxtFilter.Text = "";
            else if (_navStack.Count > 1)
                BtnBack_Click(sender, e);
            else
                Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && LstItems.Items.Count > 0)
        {
            var row = LstItems.SelectedItem as SubmenuRow ?? LstItems.Items[0] as SubmenuRow;
            if (row != null)
                ActivateRow(row);
            e.Handled = true;
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        if (!_suppressDeactivate)
        {
            try { Close(); } catch { }
        }
    }

    public bool IsPointerInside() => IsMouseOver;

    private class SubmenuRow
    {
        public DockAppEntry Entry { get; set; } = null!;
        public string Name { get; set; } = "";
        public string SubText { get; set; } = "";
        public string RightGlyph { get; set; } = "";
        public Visibility ActionVisibility { get; set; } = Visibility.Visible;
        public string PinTip { get; set; } = "";
        public string AdminTip { get; set; } = "";
        public ImageSource? Icon { get; set; }
    }
}
