using System.Globalization;

namespace PackageDockBar;

public static class Loc
{
    public static string CurrentLanguage { get; private set; } = "en";
    public static event Action? LanguageChanged;

    private static readonly Dictionary<string, string> En = new()
    {
        ["AppTitle"] = "PackageDockBar",
        ["SearchPlaceholder"] = "Search apps...",
        ["SearchPaletteTitle"] = "Quick Launch — Search All Apps & Tools (Ctrl+Space)",
        ["SearchPaletteHint"] = "Type to search across Scoop, Chocolatey, NirSoft, Sysinternals, and custom folders...",
        ["SubmenuSearchHint"] = "Filter tools in this folder...",
        ["PinSection"] = "Pinned",
        ["AllSection"] = "Packages",

        ["CtxRun"] = "Launch",
        ["CtxRunAdmin"] = "Run as Administrator",
        ["CtxOpenFolder"] = "Open Folder in Explorer",
        ["CtxOpenTerminal"] = "Open in Terminal",
        ["CtxPin"] = "Pin to Main Bar",
        ["CtxUnpin"] = "Unpin from Main Bar",
        ["CtxPromoteFolder"] = "Pin as Separate Menu on Bar",
        ["CtxUnpromoteFolder"] = "Remove Separate Menu from Bar",
        ["CtxHide"] = "Hide from Bar",

        ["MenuDockEdge"] = "Dock Edge",
        ["EdgeTop"] = "Top",
        ["EdgeBottom"] = "Bottom",
        ["EdgeLeft"] = "Left",
        ["EdgeRight"] = "Right",
        ["EdgeFloating"] = "Floating (Free Move)",

        ["MenuStick"] = "Stick (Reserve Screen Space / AppBar)",
        ["MenuTopmost"] = "Always on Top",
        ["MenuAutoHide"] = "Auto-Hide",
        ["MenuLock"] = "Lock Position",
        ["MenuShowLabels"] = "Show Labels",
        ["MenuGroupBySource"] = "Group Scoop / Chocolatey as Single Icon",
        ["MenuHoverOpen"] = "Open Menus on Hover",
        ["MenuIconSize"] = "Icon Size",
        ["SizeSmall"] = "Small (18 px)",
        ["SizeMedium"] = "Medium (24 px)",
        ["SizeLarge"] = "Large (32 px)",
        ["MenuRefresh"] = "Refresh Packages",
        ["MenuSettings"] = "Sources & Settings...",
        ["MenuAutoStart"] = "Start with Windows",
        ["MenuLang"] = "Language: EN → TR",
        ["MenuTheme"] = "Theme",
        ["ThemeAcrylic"] = "Acrylic Glass",
        ["ThemeDark"] = "Dark",
        ["ThemeLight"] = "Light",
        ["MenuShowRecents"] = "Show Recent Apps Menu",
        ["RecentsTitle"] = "Recent Apps",
        ["CtxCustomIcon"] = "Set Custom Icon...",
        ["CtxResetIcon"] = "Reset Custom Icon",
        ["DlgSelectIcon"] = "Select an icon (.ico, .png, .exe)",
        ["QuickPinTip"] = "Pin / Unpin on Main Bar",
        ["QuickAdminTip"] = "Run as Administrator",
        ["MenuExit"] = "Exit",

        ["TipDrag"] = "Drag to any screen edge (Top, Bottom, Left, Right) or detach as Floating bar",
        ["TipSearch"] = "Quick Search (Ctrl+Space)",
        ["TipStick"] = "Stick / Reserve Desktop Space (AppBar)",
        ["TipTopmost"] = "Always on Top",
        ["TipSettings"] = "Settings & Package Sources",

        ["SettingsTitle"] = "PackageDockBar Settings",
        ["SettingsSources"] = "Package & Tool Sources",
        ["SettingsScanScoop"] = "Scan Scoop packages (%USERPROFILE%\\scoop\\apps)",
        ["SettingsScanChoco"] = "Scan Chocolatey packages (%ProgramData%\\chocolatey)",
        ["SettingsFilterUninstallers"] = "Hide uninstaller & updater executables (smart filtering)",
        ["SettingsCustomFolders"] = "Custom Tool Folders (Sysinternals, Portable Apps, etc.)",
        ["BtnAddFolder"] = "+ Add Folder",
        ["BtnRemoveFolder"] = "Remove",
        ["SettingsBehavior"] = "Bar Behavior & Appearance",
        ["SettingsStick"] = "Stick to edge (reserve desktop workspace)",
        ["SettingsTopmost"] = "Always on Top",
        ["SettingsAutoHide"] = "Auto-Hide when mouse leaves",
        ["SettingsShowLabels"] = "Show app labels next to icons",
        ["SettingsOpacity"] = "Bar Opacity:",
        ["SettingsHiddenReset"] = "Restore Hidden Items ({0})",
        ["BtnSave"] = "Save & Rescan",
        ["BtnCancel"] = "Cancel",

        ["SourceScoop"] = "Scoop",
        ["SourceChoco"] = "Chocolatey",
        ["SourceCustom"] = "Folder",
        ["ToolsCount"] = "{0} tools",
        ["TrayShow"] = "Show / Focus PackageDockBar",
        ["LaunchFailed"] = "Failed to launch '{0}':\n{1}"
    };

    private static readonly Dictionary<string, string> Tr = new()
    {
        ["AppTitle"] = "PackageDockBar",
        ["SearchPlaceholder"] = "Uygulama ara...",
        ["SearchPaletteTitle"] = "Hızlı Başlat — Tüm Uygulama ve Araçlarda Ara (Ctrl+Space)",
        ["SearchPaletteHint"] = "Scoop, Chocolatey, NirSoft, Sysinternals ve özel klasörlerde anlık ara...",
        ["SubmenuSearchHint"] = "Bu paketteki araçları filtrele...",
        ["PinSection"] = "Sabitlenenler",
        ["AllSection"] = "Paketler",

        ["CtxRun"] = "Çalıştır",
        ["CtxRunAdmin"] = "Yönetici Olarak Çalıştır",
        ["CtxOpenFolder"] = "Klasörü Explorer'da Aç",
        ["CtxOpenTerminal"] = "Terminalde Aç",
        ["CtxPin"] = "Ana Bara Sabitle",
        ["CtxUnpin"] = "Sabitlemeyi Kaldır",
        ["CtxPromoteFolder"] = "Ana Barda Ayrı Menü Yap",
        ["CtxUnpromoteFolder"] = "Ayrı Menüyü Bardan Kaldır",
        ["CtxHide"] = "Bardan Gizle",

        ["MenuDockEdge"] = "Kenar Konumu",
        ["EdgeTop"] = "Üst (Top)",
        ["EdgeBottom"] = "Alt (Bottom)",
        ["EdgeLeft"] = "Sol (Left)",
        ["EdgeRight"] = "Sağ (Right)",
        ["EdgeFloating"] = "Serbest (Floating)",

        ["MenuStick"] = "Stick (Ekran Alanını Ayır / AppBar)",
        ["MenuTopmost"] = "Her Zaman Üstte (Topmost)",
        ["MenuAutoHide"] = "Otomatik Gizle (Auto-Hide)",
        ["MenuLock"] = "Konumu Kilitle",
        ["MenuShowLabels"] = "İsim Etiketlerini Göster",
        ["MenuGroupBySource"] = "Scoop / Chocolatey'i Tek İkon Altında Grupla",
        ["MenuHoverOpen"] = "Üzerine Gelince Menü Aç",
        ["MenuIconSize"] = "Simge Boyutu",
        ["SizeSmall"] = "Küçük (18 px)",
        ["SizeMedium"] = "Orta (24 px)",
        ["SizeLarge"] = "Büyük (32 px)",
        ["MenuRefresh"] = "Paketleri Yeniden Tara",
        ["MenuSettings"] = "Kaynaklar ve Ayarlar...",
        ["MenuAutoStart"] = "Windows ile Otomatik Başlat",
        ["MenuLang"] = "Dil: TR → EN",
        ["MenuTheme"] = "Tema",
        ["ThemeAcrylic"] = "Acrylic Cam (Windows 11)",
        ["ThemeDark"] = "Koyu (Dark)",
        ["ThemeLight"] = "Açık (Light)",
        ["MenuShowRecents"] = "Son Kullanılanlar Menüsünü Göster",
        ["RecentsTitle"] = "Son Kullanılanlar",
        ["CtxCustomIcon"] = "Özel İkon Seç...",
        ["CtxResetIcon"] = "Özel İkonu Sıfırla",
        ["DlgSelectIcon"] = "İkon seçin (.ico, .png, .exe)",
        ["QuickPinTip"] = "Ana Bara Sabitle / Kaldır",
        ["QuickAdminTip"] = "Yönetici Olarak Çalıştır",
        ["MenuExit"] = "Çıkış",

        ["TipDrag"] = "Ekranın herhangi bir kenarına (Üst, Alt, Sol, Sağ) sürükleyin veya serbest bırakın",
        ["TipSearch"] = "Hızlı Arama (Ctrl+Space)",
        ["TipStick"] = "Stick / Masaüstü Alanını Ayır (AppBar)",
        ["TipTopmost"] = "Her Zaman Üstte",
        ["TipSettings"] = "Ayarlar ve Paket Kaynakları",

        ["SettingsTitle"] = "PackageDockBar Ayarları",
        ["SettingsSources"] = "Paket ve Araç Kaynakları",
        ["SettingsScanScoop"] = "Scoop paketlerini tara (%USERPROFILE%\\scoop\\apps)",
        ["SettingsScanChoco"] = "Chocolatey paketlerini tara (%ProgramData%\\chocolatey)",
        ["SettingsFilterUninstallers"] = "Uninstaller ve güncelleyici .exe dosyalarını gizle (akıllı filtreleme)",
        ["SettingsCustomFolders"] = "Özel Araç Klasörleri (Sysinternals, Taşınabilir Araçlar vb.)",
        ["BtnAddFolder"] = "+ Klasör Ekle",
        ["BtnRemoveFolder"] = "Kaldır",
        ["SettingsBehavior"] = "Bar Davranışı ve Görünüm",
        ["SettingsStick"] = "Kenara yapış (ekran çalışma alanını ayır)",
        ["SettingsTopmost"] = "Her Zaman Üstte",
        ["SettingsAutoHide"] = "Fare ayrılınca otomatik gizle",
        ["SettingsShowLabels"] = "Simgelerin yanında uygulama adını göster",
        ["SettingsOpacity"] = "Bar Şeffaflığı:",
        ["SettingsHiddenReset"] = "Gizlenen Öğeleri Geri Getir ({0})",
        ["BtnSave"] = "Kaydet ve Tara",
        ["BtnCancel"] = "İptal",

        ["SourceScoop"] = "Scoop",
        ["SourceChoco"] = "Chocolatey",
        ["SourceCustom"] = "Klasör",
        ["ToolsCount"] = "{0} araç",
        ["TrayShow"] = "PackageDockBar'ı Göster",
        ["LaunchFailed"] = "'{0}' başlatılamadı:\n{1}"
    };

    public static void Initialize()
    {
        var saved = DockSettings.Current.Language?.ToLowerInvariant();
        if (saved is "en" or "tr")
        {
            CurrentLanguage = saved;
            return;
        }
        var osLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        CurrentLanguage = osLang.Equals("tr", StringComparison.OrdinalIgnoreCase) ? "tr" : "en";
    }

    public static void ToggleLanguage()
    {
        CurrentLanguage = CurrentLanguage == "tr" ? "en" : "tr";
        DockSettings.Current.Language = CurrentLanguage;
        DockSettings.Save();
        LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        var dict = CurrentLanguage == "tr" ? Tr : En;
        if (dict.TryGetValue(key, out var val)) return val;
        if (En.TryGetValue(key, out var fb)) return fb;
        return key;
    }

    public static string F(string key, params object[] args) => string.Format(T(key), args);
}
