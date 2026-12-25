using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace WinPanel
{
    // UWP / Store apps (Alarm, Calculator, Settings, ...) do not live in the file
    // system: they are shell items in the virtual AppsFolder. This wrapper
    // enumerates that folder and pulls per-app icons through IShellItemImageFactory.
    // Everything is fail-soft: on any error the caller gets an empty result.
    public static class ShellItemApi
    {
        private static readonly Guid FOLDERID_AppsFolder = new Guid("1ac8c5a9-1443-4c9d-ab76-5bcc0ff99b6e");
        private static readonly Guid BHID_EnumItems = new Guid("94f60519-2850-4924-aa5a-d15e8486af39");
        private static readonly Guid IID_IShellItem = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
        private static readonly Guid IID_IShellItemImageFactory = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");

        private const uint SIGDN_NORMALDISPLAY = 0x80058000;
        private const uint SIGDN_DESKTOPABSOLUTEPARSING = 0x80028000;
        private const uint SIIGBF_ICONONLY = 4;
        private const uint SIIGBF_THUMBNAILONLY = 8;
        private const uint SIIGBF_BIGGERSIZEOK = 1;

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            [PreserveSig] int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetParent(out IntPtr ppsi);
            [PreserveSig] int GetDisplayName(uint sigdnName, out IntPtr ppszName);
            [PreserveSig] int GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            [PreserveSig] int Compare(IntPtr psi, uint hint, out int piOrder);
        }

        [ComImport, Guid("70629033-E363-4A28-A567-0DB78006E6D7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumShellItems
        {
            [PreserveSig] int Next(uint celt, out IShellItem rgelt, out uint pceltFetched);
            [PreserveSig] int Skip(uint celt);
            [PreserveSig] int Reset();
            [PreserveSig] int Clone(out IEnumShellItems ppenum);
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, uint flags, out IntPtr phbm);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx; public int cy; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

        // Resolves indirect strings ("@{package?ms-resource:...}") into the
        // actual localized text; used by the registry fallback enumerator.
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr hgdiobj, int cbBuffer, ref BITMAP lpvObject);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, byte[] bits, ref BITMAPINFO bmi, uint usage);

        // GetDC/ReleaseDC live in user32, not gdi32 (a wrong lib name made every
        // HBITMAP conversion throw EntryPointNotFound and silently return null).
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType; public int bmWidth; public int bmHeight;
            public int bmWidthBytes; public ushort bmPlanes; public ushort bmBitsPixel; public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth; public int biHeight;
            public ushort biPlanes; public ushort biBitCount; public uint biCompression;
            public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
            public uint biClrUsed; public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors; // palette unused for 32bpp
        }

        public class UwpApp
        {
            public string Name;       // localized display name ("Калькулятор")
            public string ParsingName; // shell parse name, launchable via explorer/shell
        }

        // True when the path is a shell namespace path (UWP app) rather than a file.
        public static bool IsShellPath(string path)
        {
            return path != null && path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase);
        }

        // Lists every app in shell:AppsFolder. May take a moment; call off the UI thread.
        // When the shell view enumerates as empty (it does on some locked-down
        // systems, even Windows' own Get-StartApps comes back empty there), the
        // per-user package repository in the registry takes over.
        public static List<UwpApp> EnumerateApps()
        {
            var res = EnumerateAppsFromShell();
            if (res.Count == 0)
            {
                AppLog.Write("EnumerateApps: shell view empty - trying the registry fallback");
                var fromRegistry = EnumerateAppsFromRegistry();
                if (fromRegistry.Count > 0) return fromRegistry;
            }
            return res;
        }

        // The shell-view enumerator: bind the known folder (or its plain parse
        // name) and walk the items. Returns an empty list on any failure.
        private static List<UwpApp> EnumerateAppsFromShell()
        {
            var res = new List<UwpApp>();
            try
            {
                // Preferred: resolve FOLDERID_AppsFolder. On locked-down systems this
                // can fail (0x80070002) while the plain "shell:AppsFolder" parse name
                // still binds, so try that as a fallback.
                string folderPath = null;
                IntPtr ptr;
                Guid knownFolder = FOLDERID_AppsFolder;
                if (SHGetKnownFolderPath(ref knownFolder, 0, IntPtr.Zero, out ptr) == 0)
                {
                    folderPath = Marshal.PtrToStringUni(ptr);
                    Marshal.FreeCoTaskMem(ptr);
                }
                if (string.IsNullOrEmpty(folderPath))
                {
                    object probe = null;
                    Guid iidProbe = IID_IShellItem;
                    try
                    {
                        SHCreateItemFromParsingName("shell:AppsFolder", IntPtr.Zero, ref iidProbe, out probe);
                    }
                    finally
                    {
                        if (probe != null) { try { Marshal.ReleaseComObject(probe); } catch { } }
                    }
                    folderPath = "shell:AppsFolder";
                }
                if (string.IsNullOrEmpty(folderPath)) return res;

                object obj = null;
                IShellItem folder = null;
                IEnumShellItems enumItems = null;
                try
                {
                    Guid iidItem = IID_IShellItem;
                    SHCreateItemFromParsingName(folderPath, IntPtr.Zero, ref iidItem, out obj);
                    folder = obj as IShellItem;
                    if (folder == null) return res;

                    Guid bhid = BHID_EnumItems;
                    Guid iidEnum = new Guid("70629033-E363-4A28-A567-0DB78006E6D7");
                    IntPtr enumPtr;
                    if (folder.BindToHandler(IntPtr.Zero, ref bhid, ref iidEnum, out enumPtr) != 0) return res;
                    try { enumItems = (IEnumShellItems)Marshal.GetObjectForIUnknown(enumPtr); }
                    finally { if (enumPtr != IntPtr.Zero) Marshal.Release(enumPtr); }

                    for (; ; )
                    {
                        IShellItem item;
                        uint fetched;
                        if (enumItems.Next(1, out item, out fetched) != 0 || fetched == 0) break;
                        try
                        {
                            IntPtr namePtr, parsePtr;
                            string name = null, parsing = null;
                            if (item.GetDisplayName(SIGDN_NORMALDISPLAY, out namePtr) == 0)
                            {
                                name = Marshal.PtrToStringUni(namePtr);
                                Marshal.FreeCoTaskMem(namePtr);
                            }
                            if (item.GetDisplayName(SIGDN_DESKTOPABSOLUTEPARSING, out parsePtr) == 0)
                            {
                                parsing = Marshal.PtrToStringUni(parsePtr);
                                Marshal.FreeCoTaskMem(parsePtr);
                            }
                            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(parsing))
                            {
                                var app = new UwpApp();
                                app.Name = name;
                                // Turn "shell:::{...}\X!App" into a launchable "shell:AppsFolder\X!App".
                                int idx = parsing.LastIndexOf('\\');
                                app.ParsingName = "shell:AppsFolder\\" + (idx >= 0 ? parsing.Substring(idx + 1) : parsing);
                                res.Add(app);
                            }
                        }
                        catch { }
                        finally { Marshal.ReleaseComObject(item); }
                    }
                }
                finally
                {
                    if (enumItems != null) { try { Marshal.ReleaseComObject(enumItems); } catch { } }
                    if (folder != null) { try { Marshal.ReleaseComObject(folder); } catch { } }
                }
            }
            catch (Exception ex) { AppLog.Write("EnumerateAppsFromShell", ex); }
            return res;
        }

        // Fallback enumerator for systems where the AppsFolder view is empty:
        // every installed packaged app is registered under HKCU's package
        // repository. Two layouts coexist there - the newer one keeps the
        // applications under "Applications" (their subkey names are full
        // AUMIDs), the legacy one puts the AppId key directly under the
        // package ("App", or a key named after the app). Frameworks and
        // resource packages have neither and drop out on their own.
        private static List<UwpApp> EnumerateAppsFromRegistry()
        {
            var res = new List<UwpApp>();
            try
            {
                using (var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(UwpApps.PackagesKey))
                {
                    if (root == null)
                    {
                        AppLog.Write("EnumerateApps: registry fallback found no package repository");
                        return res;
                    }
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var full in root.GetSubKeyNames())
                    {
                        try
                        {
                            string family = UwpApps.FamilyOf(full);
                            if (family == null) continue;
                            string namePart = full.Substring(0, full.IndexOf('_'));
                            // System-infrastructure packages whose entries never
                            // show in Start: the Windows Feature Experience Pack
                            // components and the out-of-box network flows.
                            if (namePart.StartsWith("MicrosoftWindows.Client.CBS", StringComparison.OrdinalIgnoreCase) ||
                                namePart.StartsWith("Microsoft.Windows.OOBENetwork", StringComparison.OrdinalIgnoreCase)) continue;
                            using (var pkg = root.OpenSubKey(full))
                            {
                                if (pkg == null) continue;
                                string pkgName = PackageDisplayName(pkg, full);

                                // Newer layout: Applications\<aumid-or-appid>.
                                using (var apps = pkg.OpenSubKey("Applications"))
                                {
                                    var appIds = apps == null ? null : apps.GetSubKeyNames();
                                    if (appIds != null)
                                        foreach (var appId in appIds)
                                        {
                                            // A subkey name with "!" already is the full AUMID.
                                            string aumid = appId.IndexOf('!') >= 0 ? appId : family + "!" + appId;
                                            AddUwpApp(res, seen, aumid, pkg, appId, pkgName);
                                        }
                                }

                                // Legacy layout: the AppId key sits directly under
                                // the package. Only "App" and a key named after the
                                // package itself are accepted - service/bridge
                                // records (LocalBridge and friends) stay out.
                                foreach (var child in pkg.GetSubKeyNames())
                                {
                                    if (string.Equals(child, "Applications", StringComparison.OrdinalIgnoreCase)) continue;
                                    if (!string.Equals(child, "App", StringComparison.OrdinalIgnoreCase) &&
                                        !string.Equals(child, namePart, StringComparison.OrdinalIgnoreCase)) continue;
                                    AddUwpApp(res, seen, family + "!" + child, pkg, child, pkgName);
                                }
                            }
                        }
                        catch { }
                    }
                }
                AppLog.Write("EnumerateApps: registry fallback found " + res.Count + " app(s)");
            }
            catch (Exception ex) { AppLog.Write("EnumerateAppsFromRegistry", ex); }
            return res;
        }

        // Appends one registry-found app unless it is a duplicate or a hidden
        // system entry (the Global.* AppIds of the Windows experience packages
        // never show in the real AppsFolder). The display name comes from the
        // application's own DisplayName value when present, the package's one
        // otherwise.
        private static void AddUwpApp(List<UwpApp> res, HashSet<string> seen, string aumid,
                                      Microsoft.Win32.RegistryKey pkg, string appIdKey, string pkgName)
        {
            if (string.IsNullOrEmpty(aumid)) return;
            int bang = aumid.IndexOf('!');
            if (bang < 0 || bang == aumid.Length - 1) return;
            if (aumid.Substring(bang + 1).StartsWith("Global.", StringComparison.OrdinalIgnoreCase)) return;
            if (!seen.Add(aumid)) return;

            string name = null;
            try
            {
                using (var app = pkg.OpenSubKey(appIdKey))
                {
                    if (app != null)
                        name = app.GetValue("DisplayName") as string;
                }
            }
            catch { }
            if (string.IsNullOrEmpty(name)) name = pkgName;
            var u = new UwpApp();
            u.Name = name;
            u.ParsingName = "shell:AppsFolder\\" + aumid;
            res.Add(u);
        }

        // Display name of a package: the DisplayName registry value is usually
        // an indirect string ("@{...?ms-resource:...}") that
        // SHLoadIndirectString resolves against the package's own resources;
        // anything it cannot resolve falls back to the bare package name.
        private static string PackageDisplayName(Microsoft.Win32.RegistryKey pkg, string fullName)
        {
            try
            {
                string raw = pkg.GetValue("DisplayName") as string;
                if (!string.IsNullOrEmpty(raw))
                {
                    var sb = new StringBuilder(1024);
                    if (SHLoadIndirectString(raw, sb, sb.Capacity, IntPtr.Zero) == 0)
                    {
                        string resolved = sb.ToString();
                        if (!string.IsNullOrEmpty(resolved) &&
                            resolved[0] != '@' &&
                            !resolved.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase))
                            return resolved;
                    }
                }
            }
            catch { }
            int nameEnd = fullName.IndexOf('_');
            return nameEnd > 0 ? fullName.Substring(0, nameEnd) : fullName;
        }

        // Icon of any shell item (works for UWP apps and normal paths alike).
        // Returns null on failure; the caller falls back to a generic icon.
        public static Bitmap GetShellIcon(string shellPath, int size)
        {
            return ShellImage(shellPath, size, SIIGBF_ICONONLY);
        }

        // Photo/video/folder preview from the shell thumbnail cache: the picture
        // itself for images, a frame for videos, the preview composed from the
        // files inside for folders (everything Explorer can preview).
        // Null when the shell cannot produce a thumbnail (no codec, unsupported).
        public static Bitmap GetShellThumbnail(string path, int size)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path)) return null;
                Bitmap bmp = ShellImage(path, size, SIIGBF_THUMBNAILONLY | SIIGBF_BIGGERSIZEOK);
                return bmp; // thumbnails come pre-fitted, no alpha trim needed
            }
            catch (Exception ex)
            {
                AppLog.Write("GetShellThumbnail " + path, ex);
                return null;
            }
        }

        private static Bitmap ShellImage(string shellPath, int size, uint flags)
        {
            IShellItemImageFactory factory = null;
            IntPtr hbm = IntPtr.Zero;
            try
            {
                if (string.IsNullOrEmpty(shellPath)) return null;
                object obj;
                Guid iid = IID_IShellItemImageFactory;
                SHCreateItemFromParsingName(shellPath, IntPtr.Zero, ref iid, out obj);
                factory = obj as IShellItemImageFactory;
                if (factory == null) return null;
                SIZE sz; sz.cx = size; sz.cy = size;
                int hr = factory.GetImage(sz, flags, out hbm);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                Bitmap bmp = BitmapFromHbitmapWithAlpha(hbm);
                DeleteObject(hbm);
                hbm = IntPtr.Zero;
                if (bmp == null) return null;
                if ((flags & SIIGBF_ICONONLY) != 0)
                {
                    bool allTrans;
                    int solidPixels;
                    Bitmap trimmed = IconExtractor.TrimTransparent(bmp, out allTrans, out solidPixels, 16);
                    if (allTrans || solidPixels < 16)
                    {
                        trimmed.Dispose();
                        return null;
                    }
                    if (!ReferenceEquals(trimmed, bmp)) bmp.Dispose();
                    return trimmed;
                }
                return bmp;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellImage " + shellPath, ex);
                return null;
            }
            finally
            {
                if (hbm != IntPtr.Zero) { try { DeleteObject(hbm); } catch { } }
                if (factory != null) { try { Marshal.ReleaseComObject(factory); } catch { } }
            }
        }

        // Copies an HBITMAP into a 32bpp ARGB Bitmap preserving the alpha channel
        // (Bitmap.FromHbitmap would lose it and render black corners).
        private static Bitmap BitmapFromHbitmapWithAlpha(IntPtr hbm)
        {
            try
            {
                var bm = new BITMAP();
                if (GetObject(hbm, System.Runtime.InteropServices.Marshal.SizeOf(typeof(BITMAP)), ref bm) == 0) return null;
                int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
                if (w <= 0 || h <= 0 || w > 2048 || h > 2048) return null;

                var bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0;

                byte[] bits = new byte[w * h * 4];
                IntPtr hdc = GetDC(IntPtr.Zero);
                try
                {
                    if (GetDIBits(hdc, hbm, 0, (uint)h, bits, ref bmi, 0) == 0) return null;
                }
                finally { ReleaseDC(IntPtr.Zero, hdc); }

                var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var rect = new Rectangle(0, 0, w, h);
                var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(bits, 0, data.Scan0, bits.Length);
                bmp.UnlockBits(data);
                return bmp;
            }
            catch (Exception ex)
            {
                AppLog.Write("BitmapFromHbitmapWithAlpha", ex);
                return null;
            }
        }
    }
}
