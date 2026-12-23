using System.Windows;

namespace PackageDockBar;

public partial class SettingsWindow : Window
{
    private readonly List<string> _folders;

    public SettingsWindow()
    {
        InitializeComponent();
        var s = DockSettings.Current;
        _folders = new List<string>(s.CustomFolders);

        Title = Loc.T("SettingsTitle");
        TxtSourcesHeader.Text = Loc.T("SettingsSources");
        ChkScoop.Content = Loc.T("SettingsScanScoop");
        ChkChoco.Content = Loc.T("SettingsScanChoco");
        ChkFilterUninstallers.Content = Loc.T("SettingsFilterUninstallers");
        TxtCustomHeader.Text = Loc.T("SettingsCustomFolders");
        BtnAddFolder.Content = Loc.T("BtnAddFolder");
        BtnRemoveFolder.Content = Loc.T("BtnRemoveFolder");
        TxtBehaviorHeader.Text = Loc.T("SettingsBehavior");
        ChkStick.Content = Loc.T("SettingsStick");
        ChkTopmost.Content = Loc.T("SettingsTopmost");
        ChkAutoHide.Content = Loc.T("SettingsAutoHide");
        ChkLabels.Content = Loc.T("SettingsShowLabels");
        TxtOpacityLabel.Text = Loc.T("SettingsOpacity");
        BtnSave.Content = Loc.T("BtnSave");
        BtnCancel.Content = Loc.T("BtnCancel");

        ChkScoop.IsChecked = s.ScanScoop;
        ChkChoco.IsChecked = s.ScanChocolatey;
        ChkFilterUninstallers.IsChecked = s.FilterUninstallers;
        ChkStick.IsChecked = s.StickAppBar;
        ChkTopmost.IsChecked = s.AlwaysOnTop;
        ChkAutoHide.IsChecked = s.AutoHide;
        ChkLabels.IsChecked = s.ShowLabels;
        SldOpacity.Value = Math.Clamp(s.BarOpacity, 0.45, 1.0);
        TxtOpacityVal.Text = $"{(int)(SldOpacity.Value * 100)}%";
        BtnResetHidden.Content = Loc.F("SettingsHiddenReset", s.HiddenItems.Count);
        BtnResetHidden.IsEnabled = s.HiddenItems.Count > 0;

        RefreshFolderList();
    }

    private void RefreshFolderList()
    {
        LstFolders.ItemsSource = null;
        LstFolders.ItemsSource = _folders;
    }

    private void SldOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TxtOpacityVal != null)
            TxtOpacityVal.Text = $"{(int)(e.NewValue * 100)}%";
    }

    private void BtnAddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = Loc.T("SettingsCustomFolders"),
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
        {
            if (!_folders.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
            {
                _folders.Add(dlg.SelectedPath);
                RefreshFolderList();
            }
        }
    }

    private void BtnRemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (LstFolders.SelectedItem is string sel)
        {
            _folders.Remove(sel);
            RefreshFolderList();
        }
    }

    private void BtnResetHidden_Click(object sender, RoutedEventArgs e)
    {
        DockSettings.Current.HiddenItems.Clear();
        BtnResetHidden.Content = Loc.F("SettingsHiddenReset", 0);
        BtnResetHidden.IsEnabled = false;
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        var s = DockSettings.Current;
        s.ScanScoop = ChkScoop.IsChecked == true;
        s.ScanChocolatey = ChkChoco.IsChecked == true;
        s.FilterUninstallers = ChkFilterUninstallers.IsChecked == true;
        s.CustomFolders = _folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        s.StickAppBar = ChkStick.IsChecked == true;
        s.AlwaysOnTop = ChkTopmost.IsChecked == true;
        s.AutoHide = ChkAutoHide.IsChecked == true;
        s.ShowLabels = ChkLabels.IsChecked == true;
        s.BarOpacity = SldOpacity.Value;
        DockSettings.Save();
        DialogResult = true;
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
