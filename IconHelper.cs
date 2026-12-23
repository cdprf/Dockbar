using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PackageDockBar;

public static class IconHelper
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

    private static ImageSource? _defaultFolderIcon;
    private static ImageSource? _defaultAppIcon;

    public static ImageSource? GetExecutableIcon(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return GetDefaultAppIcon();

        return Cache.GetOrAdd(exePath, path =>
        {
            try
            {
                if (!File.Exists(path))
                    return GetDefaultAppIcon();

                using var icon = Icon.ExtractAssociatedIcon(path);
                if (icon != null)
                {
                    var img = ToFrozenBitmapSource(icon.Handle);
                    if (img != null) return img;
                }

                var shfi = new SHFILEINFO();
                var res = SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try { return ToFrozenBitmapSource(shfi.hIcon); }
                    finally { DestroyIcon(shfi.hIcon); }
                }
            }
            catch { }

            return GetDefaultAppIcon();
        });
    }

    public static ImageSource? GetFolderIcon(string? folderPath = null)
    {
        if (!string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath))
        {
            return Cache.GetOrAdd("DIR:" + folderPath, _ =>
            {
                var shfi = new SHFILEINFO();
                var res = SHGetFileInfo(folderPath, FILE_ATTRIBUTE_DIRECTORY, ref shfi,
                    (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try { return ToFrozenBitmapSource(shfi.hIcon); }
                    finally { DestroyIcon(shfi.hIcon); }
                }
                return GetDefaultFolderIcon();
            });
        }

        return GetDefaultFolderIcon();
    }

    public static ImageSource? LoadCustomIcon(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        return Cache.GetOrAdd("CUSTOM:" + filePath, path =>
        {
            try
            {
                if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    {
                        using var ico = new Icon(path, 48, 48);
                        return ToFrozenBitmapSource(ico.Handle);
                    }
                    return GetExecutableIcon(path);
                }

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 64;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        });
    }

    private static ImageSource? GetDefaultFolderIcon()
    {
        if (_defaultFolderIcon != null) return _defaultFolderIcon;
        var shfi = new SHFILEINFO();
        var res = SHGetFileInfo("folder", FILE_ATTRIBUTE_DIRECTORY, ref shfi,
            (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES);
        if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
        {
            try { _defaultFolderIcon = ToFrozenBitmapSource(shfi.hIcon); }
            finally { DestroyIcon(shfi.hIcon); }
        }
        return _defaultFolderIcon;
    }

    private static ImageSource? GetDefaultAppIcon()
    {
        if (_defaultAppIcon != null) return _defaultAppIcon;
        try { _defaultAppIcon = ToFrozenBitmapSource(SystemIcons.Application.Handle); }
        catch { }
        return _defaultAppIcon;
    }

    private static ImageSource? ToFrozenBitmapSource(IntPtr hIcon)
    {
        if (hIcon == IntPtr.Zero) return null;
        var src = Imaging.CreateBitmapSourceFromHIcon(
            hIcon,
            Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions());
        src.Freeze();
        return src;
    }
}
