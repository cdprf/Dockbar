using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PackageDockBar;

public partial class QuickSearchWindow : Window
{
    private readonly List<DockAppEntry> _allExecutables;
    private readonly Action<DockAppEntry> _onLaunch;

    public QuickSearchWindow(List<DockAppEntry> rootEntries, Action<DockAppEntry> onLaunch)
    {
        InitializeComponent();
        _onLaunch = onLaunch;
        TxtHint.Text = Loc.T("SearchPaletteHint");

        _allExecutables = FlattenExecutables(rootEntries)
            .GroupBy(e => e.ExecutablePath, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        UpdateResults();
        Loaded += (_, _) => TxtQuery.Focus();
    }

    private static IEnumerable<DockAppEntry> FlattenExecutables(IEnumerable<DockAppEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsFolder)
            {
                foreach (var child in FlattenExecutables(e.Children))
                    yield return child;
            }
            else if (!string.IsNullOrWhiteSpace(e.ExecutablePath))
            {
                yield return e;
            }
        }
    }

    private void UpdateResults()
    {
        var q = (TxtQuery.Text ?? "").Trim();
        IEnumerable<DockAppEntry> seq = _allExecutables;

        if (!string.IsNullOrEmpty(q))
        {
            seq = seq.Where(e =>
                e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.PackageName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.ExecutablePath.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var items = seq.Take(60).Select(e =>
        {
            e.Icon ??= IconHelper.GetExecutableIcon(e.ExecutablePath);
            return new SearchResultItem
            {
                Entry = e,
                Icon = e.Icon,
                Badge = string.IsNullOrEmpty(e.PackageName) ? e.SourceBadge : $"{e.SourceBadge} • {e.PackageName}"
            };
        }).ToList();

        LstResults.ItemsSource = items;
        if (items.Count > 0) LstResults.SelectedIndex = 0;
    }

    private void TxtQuery_TextChanged(object sender, TextChangedEventArgs e) => UpdateResults();

    private void LaunchSelected()
    {
        if (LstResults.SelectedItem is SearchResultItem item)
        {
            Close();
            _onLaunch(item.Entry);
        }
    }

    private void LstResults_MouseDoubleClick(object sender, MouseButtonEventArgs e) => LaunchSelected();

    private void LstResults_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => LaunchSelected();

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            LaunchSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && LstResults.Items.Count > 0)
        {
            LstResults.SelectedIndex = Math.Min(LstResults.Items.Count - 1, LstResults.SelectedIndex + 1);
            LstResults.ScrollIntoView(LstResults.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && LstResults.Items.Count > 0)
        {
            LstResults.SelectedIndex = Math.Max(0, LstResults.SelectedIndex - 1);
            LstResults.ScrollIntoView(LstResults.SelectedItem);
            e.Handled = true;
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        try { Close(); } catch { }
    }

    private class SearchResultItem
    {
        public DockAppEntry Entry { get; set; } = null!;
        public string Badge { get; set; } = "";
        public ImageSource? Icon { get; set; }
    }
}
