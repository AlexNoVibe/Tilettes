using System;
using System.Collections.Generic;
using System.IO;

namespace WinPanel
{
    public class Settings
    {
        // The window always starts exactly with this size; resizing during a session
        // does not change it (only the position is remembered).
        public int StartupWidth { get; set; }
        public int StartupHeight { get; set; }
        public int WindowX { get; set; }
        public int WindowY { get; set; }
        public bool MinimizeToTray { get; set; }
        public bool OpenFoldersInPopup { get; set; }
        // Max columns in popup folder windows (1..12, default 4).
        public int FolderPopupColumns { get; set; }
        // What "Open containing folder" reveals for shortcuts:
        // 0 = tile file (inside ico\), 1 = source shortcut skipping ico\ (default), 2 = final target file.
        public int OpenContainingFolderMode { get; set; }
        // Opt-in: re-home the panel to the current virtual desktop on every
        // show. Off by default - on systems without the desktop COM component
        // the re-home falls back to recreating the window handle, a burst of
        // DWM churn at each summon that can flash neighboring windows.
        public bool MoveToCurrentDesktopOnShow { get; set; }
        public bool EditMode { get; set; }
        // Edit button state: 0 = off, 1 = edit, 2 = multi-select (red).
        public int EditModeState { get; set; }

        // Grid visibility: quick toggle button on the main panel
        public bool GridVisible { get; set; }
        // Hotkey to show the window, e.g. "Ctrl+J" ("None" = disabled)
        public string HotkeyShow { get; set; }
        // Ctrl+Click on a folder opens the mini explorer window
        public bool MiniExplorerCtrlClick { get; set; }

        // Mini explorer window state (0 = open at the default large size)
        public int MiniExplorerW { get; set; }
        public int MiniExplorerH { get; set; }
        public int MiniExplorerX { get; set; }
        public int MiniExplorerY { get; set; }
        // Bookmarks side panel visibility in the mini explorer
        public bool MiniExplorerBookmarks { get; set; }
        // Top bookmarks bar visibility; console height percent (default 40)
        public bool MiniExplorerTopBar { get; set; }
        public int MiniExplorerConsole { get; set; }
        // Bookmarks panel width in the mini explorer, percent of the window width (default 18)
        public int MiniExplorerBm { get; set; }
        // Mini explorer console font size, stored x10 (85 = 8.5pt); Ctrl+wheel zooms
        public int ConsoleFontSizeX10 { get; set; }

        // Folder auto-exit: while inside a folder (same-window mode), return back
        // after this many seconds without any mouse/keyboard activity (0 = off)
        public int FolderAutoExitSeconds { get; set; }

        // Program that opens directories instead of the system default (Explorer):
        // a path to a .exe (Total Commander etc.). Empty, "explorer.exe" or a
        // missing file keeps the system default. The folder is passed as the one
        // quoted argument.
        public string FolderOpenProgram { get; set; }

        // Preset selected in Settings ("explorer", "totalcmd", "custom").
        // Empty = auto-detect from FolderOpenProgram for backward compatibility.
        public string FolderOpenPreset { get; set; }

        // Ctrl + right-click on a folder tile runs this command with the folder
        // as the parameter ("%1" = the quoted folder path), e.g. wt -d "%1".
        // Empty = Mini Explorer opens on the folder.
        public string FolderConsole { get; set; }

        // Preset selected in Settings ("mini", "cmd", "powershell", "wt", "custom").
        // Empty = auto-detect from FolderConsole for backward compatibility.
        public string FolderConsolePreset { get; set; }

        // A left click on the taskbar Start button (screen corner) opens the
        // panel instead of the Start menu. Independent of HotkeyWin (the key).
        public bool HotkeyStartClick { get; set; }

        // Tiles open by double click (false = single click, the classic behavior).
        public bool TilesOpenByDoubleClick { get; set; }

        // Search results open by double click (true = the classic behavior;
        // false = a single click opens the result).
        public bool SearchOpenByDoubleClick { get; set; }

        // UI language: "ru" or "en"
        public string Language { get; set; }
        // Bilingual search layout pair code (paired with English, e.g. "ru" -> RU-EN, "de" -> DE-EN)
        public string SearchLangPair { get; set; }

        // Autostart / window behaviour
        public bool AutoStart { get; set; }
        public bool AutoStartMinimized { get; set; }
        public bool TrayIconAlways { get; set; }
        public bool KeepActiveTab { get; set; }
        public string ActiveTab { get; set; }
        // When set to a tab name, every panel show (hotkey, start-button click,
        // un-minimize, first start) lands on that tab instead of the last used
        // one. Empty = the classic remember-last behavior.
        public string ShowTabName { get; set; }

        // Panel search tuning
        public int SearchFuzzyLevel { get; set; }     // 0 = exact only, 1..3 = looser fuzzy
        public bool SearchInMeta { get; set; }        // exe name, product, company
        public bool SearchInPaths { get; set; }       // full path text
        public bool SearchInDesc { get; set; }        // FileDescription / shortcut description
        // Include the mirrored Start Menu tab ("Пуск") in panel search results.
        public bool SearchInStart { get; set; }
        public int SearchBoxFontSize { get; set; }
        public string SearchBoxFontColor { get; set; }
        public string SearchBoxFontName { get; set; }
        public int SearchResultsFontSize { get; set; }
        public string SearchResultsFontColor { get; set; }
        public string SearchResultsFontName { get; set; }
        // Maximum number of past-search entries to show above results (0 = unlimited)
        public int SearchPastResultsLimit { get; set; }
        // Maximum number of regular search results to show (0 = unlimited)
        public int SearchRegularResultsLimit { get; set; }

        public int GridTransparency { get; set; }
        // Default aura transparency for all tiles, percent (the per-tile aura
        // dialog can override the transparency of a single tile).
        public int AuraTransparency { get; set; }
        // Extra highlight intensity (0..100%) for the active top tab; 0 = default.
        public int ActiveTabHighlight { get; set; }
        public int GridColumns { get; set; }
        public int GridRows { get; set; }
        // Extra tile rows BELOW the visible grid, same cell size; reachable by
        // scrolling down. 0 = off (the panel never scrolls).
        public int GridExtraRows { get; set; }
        public int DefaultItemSize { get; set; }
        public bool IsLightTheme { get; set; }

        // Icon size inside a tile, percent of the default (100 = as designed)
        public int IconScale { get; set; }

        // Fonts: size, color (hex, empty = theme default) and family per group
        public int FontItemsSize { get; set; }
        public string FontItemsColor { get; set; }
        public string FontItemsName { get; set; }

        public int FontTabsSize { get; set; }
        public string FontTabsColor { get; set; }
        public string FontTabsName { get; set; }

        public int FontUiSize { get; set; }
        public string FontUiColor { get; set; }
        public string FontUiName { get; set; }
        public int FontGroupsSize { get; set; }
        public string FontGroupsColor { get; set; }
        public string FontGroupsName { get; set; }
        public int FontGroupsStyle { get; set; }
        public int FontGroupsAlign { get; set; }
        // Default appearance for newly created groups
        public string GroupDefaultBgColor { get; set; }
        public int GroupDefaultBgTransparency { get; set; }
        public int GroupDefaultBorderWidth { get; set; }
        public int GroupDefaultCornerRadius { get; set; }
        public bool GroupDefaultCoverTiles { get; set; }
        public bool HideGroupCreateHint { get; set; }

        // Full backup every N days (0 = off); stored into autoBackup\ as a zip.
        public int BackupDays { get; set; }
        public string LastBackupDate { get; set; }

        // Mirror the system Start Menu into the "Пуск" tab every N hours (0 = off).
        public int StartMenuSyncHours { get; set; }
        public string LastSyncDate { get; set; }

        // Remember what the user searched and opened (panel search history).
        public bool SearchSaveHistory { get; set; }

        // Capture the physical Win key (both) to show the panel instead of Start.
        public bool HotkeyWin { get; set; }

        // Decorative skin id ("" = disabled); see Skins.cs
        public string SkinName { get; set; }

        // First-start welcome window was shown and answered (the flag makes it
        // strictly once per data folder, also for users upgrading from older builds).
        public bool FirstRunDone { get; set; }

        // Update check (GitHub Releases; install is a stub — see UpdateChecker).
        public bool UpdateCheckEnabled { get; set; }
        public int UpdateCheckDays { get; set; }
        public bool UpdateAutoInstall { get; set; }
        public string LastUpdateCheck { get; set; }

        // Tile label display options — DISPLAY ONLY: the stored names
        // (records.xml), all paths and the search metadata are never touched,
        // unticking any of these brings the full label back.
        public bool LabelTwoRows { get; set; }      // tall tiles wrap the label onto two rows
        public bool LabelTrimShortcut { get; set; } // hide " - Shortcut" / " — ярлык" (dash variants, several languages)
        public bool LabelTrimExtension { get; set; } // hide the real extension of the item's path (.mp4 …)
        public int LabelAlign2Rows { get; set; }     // horizontal alignment of the two-row label: 0 left, 1 center, 2 right
        // Hold Ctrl -> tiles show their full (untruncated) name while the key is down.
        public bool LabelCtrlFullNames { get; set; }

        // Panel UI toggles: the optional Help ("?") button in the top-right
        // action row, the auto-collapse of the window after any tile opens
        // (the ⇩ toggle button), and snapping the window to WindowX/WindowY
        // from this file at every show.
        public bool ShowHelpButton { get; set; }
        public bool CollapseOnTileClick { get; set; }
        public bool AlwaysOpenAtSavedPos { get; set; }

        public Settings()
        {
            StartupWidth = 900;
            StartupHeight = 800;
            WindowX = 100;
            WindowY = 100;
            MinimizeToTray = true;
            OpenFoldersInPopup = false;
            FolderPopupColumns = 4;
            OpenContainingFolderMode = 1;
            MoveToCurrentDesktopOnShow = false;
            // First-run defaults: grid visible and adding icons (edit mode) allowed.
            EditMode = true;
            EditModeState = 1;
            GridVisible = true;
            HotkeyShow = "Ctrl+Q";
            MiniExplorerCtrlClick = true;
            MiniExplorerBookmarks = true;
            MiniExplorerTopBar = true;
            MiniExplorerConsole = 40;
            MiniExplorerBm = 18;
            ConsoleFontSizeX10 = 140;
            FolderAutoExitSeconds = 15;
            FolderOpenProgram = "";
            FolderOpenPreset = "";
            FolderConsole = "";
            FolderConsolePreset = "";
            Language = "ru";
            SearchLangPair = "ru";
            AutoStart = false;
            AutoStartMinimized = false;
            TrayIconAlways = true;
            KeepActiveTab = true;
            ActiveTab = "";
            ShowTabName = "";
            SearchFuzzyLevel = 2;
            SearchInMeta = true;
            SearchInPaths = true;
            SearchInDesc = true;
            SearchInStart = true;
            SearchBoxFontSize = 14;
            SearchBoxFontColor = "";
            SearchBoxFontName = "Segoe UI";
            SearchResultsFontSize = 14;
            SearchResultsFontColor = "";
            SearchResultsFontName = "Segoe UI";
            SearchPastResultsLimit = 10;
            SearchRegularResultsLimit = 30;

            GridTransparency = 50;
            AuraTransparency = 55;
            ActiveTabHighlight = 0;
            GridColumns = 16;
            GridRows = 16;
            GridExtraRows = 0;
            DefaultItemSize = 2;
            // Mint is the factory look; IsLightTheme follows the skin (mint is
            // a light skin) so every dark/light branch agrees with it.
            IsLightTheme = true;

            IconScale = 100;

            FontItemsSize = 14;
            FontItemsColor = "";
            FontItemsName = "Segoe UI";

            FontTabsSize = 14;
            FontTabsColor = "";
            FontTabsName = "Segoe UI";

            FontUiSize = 14;
            FontUiColor = "";
            FontUiName = "Segoe UI";
            FontGroupsSize = 14;
            FontGroupsColor = "";
            FontGroupsName = "Segoe UI";
            FontGroupsStyle = 1;
            FontGroupsAlign = 0;
            GroupDefaultBgColor = "808080";
            GroupDefaultBgTransparency = 94;
            GroupDefaultBorderWidth = 2;
            GroupDefaultCornerRadius = 12;
            GroupDefaultCoverTiles = true;
            HideGroupCreateHint = false;

            BackupDays = 7;
            LastBackupDate = "";
            StartMenuSyncHours = 24;
            LastSyncDate = "";
            SearchSaveHistory = true;
            // Opt-in (was true): the WH_KEYBOARD_LL global hook is a classic
            // heuristic trigger for security software, and a fresh sandbox run
            // used to install it immediately. Users who want the Win key to open
            // the panel enable it in Settings; existing settings.ini values are
            // untouched by this default.
            HotkeyWin = false;
            HotkeyStartClick = false;
            TilesOpenByDoubleClick = false;
            SearchOpenByDoubleClick = true;
            SkinName = "mint";
            FirstRunDone = false;
            UpdateCheckEnabled = true;
            // The first check happens UpdateCheckDays days after the very first
            // start (the welcome window stamps LastUpdateCheck), not instantly.
            UpdateCheckDays = 3;
            UpdateAutoInstall = false;
            LastUpdateCheck = "";

            LabelTwoRows = true;
            LabelTrimShortcut = true;
            LabelTrimExtension = true;
            LabelCtrlFullNames = true;
            LabelAlign2Rows = 1;

            ShowHelpButton = true;
            CollapseOnTileClick = false;
            AlwaysOpenAtSavedPos = false;
        }

        // First start on a small monitor: the factory 900x800 window at Y=100
        // hangs off the bottom of screens shorter than ~900px. Shrinks the
        // factory size to fit (about -15% on the borderline case, more on very
        // small laptops), keeps the aspect ratio and trims the grid rows AND
        // columns by the same factor so the tiles stay square. Runs once per
        // fresh install (FirstRunDone is still false, nothing is saved yet);
        // existing settings.ini files never hit this path.
        public static void FitFirstStartToScreen(Settings s, System.Drawing.Rectangle workArea)
        {
            try
            {
                if (workArea.Width <= 0 || workArea.Height <= 0) return;
                double scale = 1.0;
                // Small monitor: cut the factory size by ~15%...
                if (workArea.Height < 900) scale = 0.85;
                // ...and never hang over the bottom edge (taskbar/edge margin).
                int bottomLimit = workArea.Bottom - 24;
                double fitted = (bottomLimit - s.WindowY) / (double)Math.Max(1, s.StartupHeight);
                if (fitted < scale) scale = fitted;
                if (scale >= 1.0) return;

                int newH = Math.Max(560, (int)Math.Round(s.StartupHeight * scale));
                int newW = Math.Max(700, (int)Math.Round(s.StartupWidth * scale));
                int newRows = Math.Max(10, (int)Math.Round(s.GridRows * scale));
                int newCols = Math.Max(10, (int)Math.Round(s.GridColumns * scale));
                s.StartupHeight = newH;
                s.StartupWidth = newW;
                s.GridRows = newRows;
                s.GridColumns = newCols;

                // Keep the window itself inside the working area.
                if (s.WindowY + newH > bottomLimit)
                    s.WindowY = Math.Max(workArea.Top, bottomLimit - newH);
                if (s.WindowX + newW > workArea.Right - 8)
                    s.WindowX = Math.Max(workArea.Left, workArea.Right - 8 - newW);
            }
            catch
            {
                // A default-size tweak is never worth failing the startup for.
            }
        }

        public static System.Drawing.Color ParseColor(string hex, System.Drawing.Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            try { return System.Drawing.ColorTranslator.FromHtml(hex); }
            catch { return fallback; }
        }

        // Font family lookup: System.Drawing.FontFamily.Families is expensive and was
        // previously enumerated on every MakeFont call (i.e. on every repaint).
        // The name->family map is built once per process.
        private static Dictionary<string, System.Drawing.FontFamily> fontFamilyCache;
        private static string[] sortedFontNames;

        private static Dictionary<string, System.Drawing.FontFamily> EnsureFontFamilyCache()
        {
            if (fontFamilyCache == null)
            {
                var map = new Dictionary<string, System.Drawing.FontFamily>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var f in System.Drawing.FontFamily.Families)
                    {
                        if (!map.ContainsKey(f.Name)) map[f.Name] = f;
                    }
                }
                catch { }
                fontFamilyCache = map;
            }
            return fontFamilyCache;
        }

        internal static string[] GetInstalledFontNames()
        {
            if (sortedFontNames == null)
            {
                var map = EnsureFontFamilyCache();
                var names = new List<string>(map.Keys);
                names.Sort(StringComparer.OrdinalIgnoreCase);
                sortedFontNames = names.ToArray();
            }
            return sortedFontNames;
        }

        private static System.Drawing.FontFamily FindFontFamily(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var map = EnsureFontFamilyCache();
            System.Drawing.FontFamily fam;
            return map.TryGetValue(name.Trim(), out fam) ? fam : null;
        }

        public static System.Drawing.Font MakeFont(string name, int size, System.Drawing.FontStyle style)
        {
            float s = size;
            if (s < 6) s = 6;
            if (s > 24) s = 24;
            var fam = FindFontFamily(name);
            if (fam != null)
            {
                try { return new System.Drawing.Font(fam, s, style); }
                catch { }
            }
            return new System.Drawing.Font("Segoe UI", s, style);
        }

        public static System.Drawing.Font MakeFont(string name, int size)
        {
            return MakeFont(name, size, System.Drawing.FontStyle.Regular);
        }

        public static Settings Load(string path)
        {
            var s = new Settings();
            if (!File.Exists(path))
            {
                return s;
            }

            try
            {
                var raw = new IniFile(path).ReadSection("Settings");
                Func<string, string> read = delegate(string key)
                {
                    string rv;
                    return raw.TryGetValue(key, out rv) ? IniFile.NormalizeIniValue(rv) : "";
                };
                Func<string, string> readRaw = delegate(string key)
                {
                    string rv;
                    return raw.TryGetValue(key, out rv) ? rv : null;
                };
                Func<string, string, string> readDef = delegate(string key, string def)
                {
                    string rv;
                    return raw.TryGetValue(key, out rv) ? IniFile.NormalizeIniValue(rv) : def;
                };

                int w, h, x, y, gt, gc, gr, dis, iscl, fis, fts, fus;
                bool m, lt, fp, em, mtd;
                if (int.TryParse(read("StartupWidth"), out w)) s.StartupWidth = w;
                if (int.TryParse(read("StartupHeight"), out h)) s.StartupHeight = h;
                if (int.TryParse(read("WindowX"), out x)) s.WindowX = x;
                if (int.TryParse(read("WindowY"), out y)) s.WindowY = y;
                if (bool.TryParse(read("MinimizeToTray"), out m)) s.MinimizeToTray = m;
                if (bool.TryParse(read("OpenFoldersInPopup"), out fp)) s.OpenFoldersInPopup = fp;
                int fpc;
                if (int.TryParse(read("FolderPopupColumns"), out fpc)) s.FolderPopupColumns = Math.Max(1, Math.Min(12, fpc));
                int ocfm;
                if (int.TryParse(read("OpenContainingFolderMode"), out ocfm)) s.OpenContainingFolderMode = Math.Max(0, Math.Min(2, ocfm));
                if (bool.TryParse(read("MoveToCurrentDesktopOnShow"), out mtd)) s.MoveToCurrentDesktopOnShow = mtd;
                if (bool.TryParse(read("EditMode"), out em)) s.EditMode = em;
                int ems;
                if (int.TryParse(read("EditModeState"), out ems) && ems >= 0 && ems <= 2) s.EditModeState = ems;

                bool gv;
                if (bool.TryParse(read("GridVisible"), out gv)) s.GridVisible = gv;
                string hk = read("HotkeyShow");
                if (!string.IsNullOrEmpty(hk)) s.HotkeyShow = hk;

                bool mx;
                if (bool.TryParse(read("MiniExplorerCtrlClick"), out mx)) s.MiniExplorerCtrlClick = mx;

                int mexw, mexh, mexx, mexy;
                if (int.TryParse(read("MiniExplorerW"), out mexw)) s.MiniExplorerW = mexw;
                if (int.TryParse(read("MiniExplorerH"), out mexh)) s.MiniExplorerH = mexh;
                if (int.TryParse(read("MiniExplorerX"), out mexx)) s.MiniExplorerX = mexx;
                if (int.TryParse(read("MiniExplorerY"), out mexy)) s.MiniExplorerY = mexy;
                bool mebm;
                if (bool.TryParse(read("MiniExplorerBookmarks"), out mebm)) s.MiniExplorerBookmarks = mebm;
                bool mtb;
                if (bool.TryParse(read("MiniExplorerTopBar"), out mtb)) s.MiniExplorerTopBar = mtb;
                int mcon;
                if (int.TryParse(read("MiniExplorerConsole"), out mcon)) s.MiniExplorerConsole = mcon;
                int mbm;
                if (int.TryParse(read("MiniExplorerBm"), out mbm)) s.MiniExplorerBm = mbm;
                int cfs;
                if (int.TryParse(read("ConsoleFontSizeX10"), out cfs) && cfs >= 60 && cfs <= 280) s.ConsoleFontSizeX10 = cfs;

                int faеx;
                if (int.TryParse(read("FolderAutoExitSeconds"), out faеx)) s.FolderAutoExitSeconds = faеx;
                string fop = readRaw("FolderOpenProgram");
                if (fop != null) s.FolderOpenProgram = fop;
                string fopp = read("FolderOpenPreset");
                if (fopp != null) s.FolderOpenPreset = fopp;
                string fcon = readRaw("FolderConsole");
                if (fcon != null) s.FolderConsole = fcon;
                string fconp = read("FolderConsolePreset");
                if (fconp != null) s.FolderConsolePreset = fconp;
                string lang = read("Language");
                if (Loc.IsSupported(lang)) s.Language = lang.ToLowerInvariant();
                string slp = read("SearchLangPair");
                if (Loc.IsSupported(slp)) s.SearchLangPair = slp.ToLowerInvariant();
                else s.SearchLangPair = s.Language;
                bool astr, astrm, tray, ktab;
                if (bool.TryParse(read("AutoStart"), out astr)) s.AutoStart = astr;
                if (bool.TryParse(read("AutoStartMinimized"), out astrm)) s.AutoStartMinimized = astrm;
                if (bool.TryParse(read("TrayIconAlways"), out tray)) s.TrayIconAlways = tray;
                if (bool.TryParse(read("KeepActiveTab"), out ktab)) s.KeepActiveTab = ktab;
                string atab = read("ActiveTab");
                if (atab != null) s.ActiveTab = atab;
                string stab = read("ShowTabName");
                if (stab != null) s.ShowTabName = stab;

                int sfz;
                if (int.TryParse(read("SearchFuzzyLevel"), out sfz)) s.SearchFuzzyLevel = sfz;
                bool sim, sip, sid, sist;
                if (bool.TryParse(read("SearchInMeta"), out sim)) s.SearchInMeta = sim;
                if (bool.TryParse(read("SearchInPaths"), out sip)) s.SearchInPaths = sip;
                if (bool.TryParse(read("SearchInDesc"), out sid)) s.SearchInDesc = sid;
                if (bool.TryParse(read("SearchInStart"), out sist)) s.SearchInStart = sist;
                int sbfs, srfs;
                if (int.TryParse(read("SearchBoxFontSize"), out sbfs)) s.SearchBoxFontSize = sbfs;
                if (int.TryParse(read("SearchResultsFontSize"), out srfs)) s.SearchResultsFontSize = srfs;
                string sbfc = read("SearchBoxFontColor"); if (sbfc != null) s.SearchBoxFontColor = sbfc;
                string sbfn = read("SearchBoxFontName"); if (!string.IsNullOrEmpty(sbfn)) s.SearchBoxFontName = sbfn;
                string srfc = read("SearchResultsFontColor"); if (srfc != null) s.SearchResultsFontColor = srfc;
                string srfn = read("SearchResultsFontName"); if (!string.IsNullOrEmpty(srfn)) s.SearchResultsFontName = srfn;

                if (int.TryParse(read("GridTransparency"), out gt)) s.GridTransparency = gt;
                if (int.TryParse(read("AuraTransparency"), out gt)) s.AuraTransparency = Math.Max(0, Math.Min(100, gt));
                if (int.TryParse(read("ActiveTabHighlight"), out gt)) s.ActiveTabHighlight = Math.Max(0, Math.Min(100, gt));
                if (int.TryParse(read("GridColumns"), out gc)) s.GridColumns = gc;
                if (int.TryParse(read("GridRows"), out gr)) s.GridRows = gr;
                int ger;
                if (int.TryParse(read("GridExtraRows"), out ger)) s.GridExtraRows = Math.Max(0, Math.Min(500, ger));
                if (int.TryParse(read("DefaultItemSize"), out dis)) s.DefaultItemSize = dis;
                if (bool.TryParse(read("IsLightTheme"), out lt)) s.IsLightTheme = lt;

                if (int.TryParse(read("IconScale"), out iscl)) s.IconScale = iscl;

                string val = read("FontItemsColor"); if (val != null) s.FontItemsColor = val;
                val = read("FontItemsName"); if (val != null && val.Length > 0) s.FontItemsName = val;
                if (int.TryParse(read("FontItemsSize"), out fis)) s.FontItemsSize = fis;

                val = read("FontTabsColor"); if (val != null) s.FontTabsColor = val;
                val = read("FontTabsName"); if (val != null && val.Length > 0) s.FontTabsName = val;
                if (int.TryParse(read("FontTabsSize"), out fts)) s.FontTabsSize = fts;

                val = read("FontUiColor"); if (val != null) s.FontUiColor = val;
                val = read("FontUiName"); if (val != null && val.Length > 0) s.FontUiName = val;
                if (int.TryParse(read("FontUiSize"), out fus)) s.FontUiSize = fus;
                int fgs;
                val = read("FontGroupsColor"); if (val != null) s.FontGroupsColor = val;
                val = read("FontGroupsName"); if (val != null && val.Length > 0) s.FontGroupsName = val;
                if (int.TryParse(read("FontGroupsSize"), out fgs)) s.FontGroupsSize = Math.Max(6, Math.Min(48, fgs));
                if (int.TryParse(read("FontGroupsStyle"), out fgs)) s.FontGroupsStyle = Math.Max(0, Math.Min(3, fgs));
                if (int.TryParse(read("FontGroupsAlign"), out fgs)) s.FontGroupsAlign = Math.Max(0, Math.Min(2, fgs));
                val = readDef("GroupDefaultBgColor", "__MISSING__"); if (val != "__MISSING__") s.GroupDefaultBgColor = val;
                if (int.TryParse(read("GroupDefaultBgTransparency"), out fgs)) s.GroupDefaultBgTransparency = Math.Max(0, Math.Min(100, fgs));
                if (int.TryParse(read("GroupDefaultBorderWidth"), out fgs)) s.GroupDefaultBorderWidth = Math.Max(0, Math.Min(12, fgs));
                if (int.TryParse(read("GroupDefaultCornerRadius"), out fgs)) s.GroupDefaultCornerRadius = Math.Max(0, Math.Min(40, fgs));
                bool gct; if (bool.TryParse(read("GroupDefaultCoverTiles"), out gct)) s.GroupDefaultCoverTiles = gct;
                if (bool.TryParse(read("HideGroupCreateHint"), out gct)) s.HideGroupCreateHint = gct;

                int bd;
                if (int.TryParse(read("BackupDays"), out bd)) s.BackupDays = Math.Max(0, Math.Min(365, bd));
                val = read("LastBackupDate"); if (val != null) s.LastBackupDate = val;
                int smh;
                if (int.TryParse(read("StartMenuSyncHours"), out smh)) s.StartMenuSyncHours = Math.Max(0, Math.Min(8760, smh));
                val = read("LastSyncDate"); if (val != null) s.LastSyncDate = val;
                bool ssh;
                if (bool.TryParse(read("SearchSaveHistory"), out ssh)) s.SearchSaveHistory = ssh;
                int sprl;
                if (int.TryParse(read("SearchPastResultsLimit"), out sprl)) s.SearchPastResultsLimit = Math.Max(1, sprl);
                int srrl;
                if (int.TryParse(read("SearchRegularResultsLimit"), out srrl)) s.SearchRegularResultsLimit = Math.Max(1, srrl);
                bool hkw;
                if (bool.TryParse(read("HotkeyWin"), out hkw)) s.HotkeyWin = hkw;
                // v0.6.5 shipped the Start button click capture bundled with the
                // Win key; v0.6.6 split it into its own setting. An ini without
                // the new key keeps the old behavior: the click capture follows
                // HotkeyWin. From the first save on, the key exists and wins.
                string hksRaw = read("HotkeyStartClick");
                bool hks;
                if (bool.TryParse(hksRaw, out hks)) s.HotkeyStartClick = hks;
                else if (hksRaw.Length == 0 && s.HotkeyWin) s.HotkeyStartClick = true;
                bool todc, sobdc;
                if (bool.TryParse(read("TilesOpenByDoubleClick"), out todc)) s.TilesOpenByDoubleClick = todc;
                if (bool.TryParse(read("SearchOpenByDoubleClick"), out sobdc)) s.SearchOpenByDoubleClick = sobdc;
                val = read("SkinName"); if (val != null) s.SkinName = val;
                bool frd, uce, uai;
                if (bool.TryParse(read("FirstRunDone"), out frd)) s.FirstRunDone = frd;
                if (bool.TryParse(read("UpdateCheckEnabled"), out uce)) s.UpdateCheckEnabled = uce;
                if (bool.TryParse(read("UpdateAutoInstall"), out uai)) s.UpdateAutoInstall = uai;
                int ucd;
                if (int.TryParse(read("UpdateCheckDays"), out ucd)) s.UpdateCheckDays = Math.Max(1, Math.Min(365, ucd));
                val = read("LastUpdateCheck"); if (val != null) s.LastUpdateCheck = val;

                bool l2r, lts, lte;
                if (bool.TryParse(read("LabelTwoRows"), out l2r)) s.LabelTwoRows = l2r;
                if (bool.TryParse(read("LabelTrimShortcut"), out lts)) s.LabelTrimShortcut = lts;
                if (bool.TryParse(read("LabelTrimExtension"), out lte)) s.LabelTrimExtension = lte;
                bool lcf;
                if (bool.TryParse(read("LabelCtrlFullNames"), out lcf)) s.LabelCtrlFullNames = lcf;
                int la2;
                if (int.TryParse(read("LabelAlign2Rows"), out la2) && la2 >= 0 && la2 <= 2) s.LabelAlign2Rows = la2;

                bool shb, cotc, aoasp;
                if (bool.TryParse(read("ShowHelpButton"), out shb)) s.ShowHelpButton = shb;
                if (bool.TryParse(read("CollapseOnTileClick"), out cotc)) s.CollapseOnTileClick = cotc;
                if (bool.TryParse(read("AlwaysOpenAtSavedPos"), out aoasp)) s.AlwaysOpenAtSavedPos = aoasp;

                // While a decorative skin is active, the light/dark flag is not
                // an independent choice: derive it from the skin's brightness so
                // the surfaces that only know IsLightTheme (settings dialog,
                // welcome, mini explorer, search accents) match the skin. This
                // also heals configs saved before this rule existed (e.g. mint
                // picked while the flag was still false = everything around the
                // panel stayed dark).
                var activeSkin = Skin.Find(s.SkinName);
                if (Skin.IsActive(activeSkin)) s.IsLightTheme = !activeSkin.IsDark;
            }
            catch (Exception ex)
            {
                // The INI reader itself never throws; an exception here means
                // something deeper - log it and heal key-by-key from defaults.
                AppLog.Write("Settings.Load", ex);
            }
            return s;
        }

        public void Save(string path)
        {
            try
            {
                // One whole-section write instead of ~90 per-key calls: every
                // WritePrivateProfileString rewrites the file, and on machines
                // with a slow antivirus filter each rewrite costs milliseconds -
                // a Save on every edit-mode toggle froze the UI for hundreds of ms.
                var lines = new List<string>
                {
                    "StartupWidth=" + StartupWidth,
                    "StartupHeight=" + StartupHeight,
                    "WindowX=" + WindowX,
                    "WindowY=" + WindowY,
                    "MinimizeToTray=" + MinimizeToTray,
                    "OpenFoldersInPopup=" + OpenFoldersInPopup,
                    "FolderPopupColumns=" + FolderPopupColumns,
                    "OpenContainingFolderMode=" + OpenContainingFolderMode,
                    "MoveToCurrentDesktopOnShow=" + MoveToCurrentDesktopOnShow,
                    "EditMode=" + EditMode,
                    "EditModeState=" + EditModeState,
                    "GridVisible=" + GridVisible,
                    "HotkeyShow=" + (string.IsNullOrEmpty(HotkeyShow) ? "Ctrl+Q" : HotkeyShow),
                    "MiniExplorerCtrlClick=" + MiniExplorerCtrlClick,
                    "MiniExplorerW=" + MiniExplorerW,
                    "MiniExplorerH=" + MiniExplorerH,
                    "MiniExplorerX=" + MiniExplorerX,
                    "MiniExplorerY=" + MiniExplorerY,
                    "MiniExplorerBookmarks=" + MiniExplorerBookmarks,
                    "MiniExplorerTopBar=" + MiniExplorerTopBar,
                    "MiniExplorerConsole=" + MiniExplorerConsole,
                    "MiniExplorerBm=" + MiniExplorerBm,
                    "ConsoleFontSizeX10=" + ConsoleFontSizeX10,
                    "FolderAutoExitSeconds=" + FolderAutoExitSeconds,
                    "FolderOpenProgram=" + (FolderOpenProgram ?? ""),
                    "FolderOpenPreset=" + (FolderOpenPreset ?? ""),
                    "FolderConsole=" + (FolderConsole ?? ""),
                    "FolderConsolePreset=" + (FolderConsolePreset ?? ""),
                    "Language=" + (string.IsNullOrEmpty(Language) ? "ru" : Language),
                    "SearchLangPair=" + (string.IsNullOrEmpty(SearchLangPair) ? (string.IsNullOrEmpty(Language) ? "ru" : Language) : SearchLangPair),
                    "AutoStart=" + AutoStart,
                    "AutoStartMinimized=" + AutoStartMinimized,
                    "TrayIconAlways=" + TrayIconAlways,
                    "KeepActiveTab=" + KeepActiveTab,
                    "ActiveTab=" + (ActiveTab == null ? "" : ActiveTab),
                    "ShowTabName=" + (ShowTabName == null ? "" : ShowTabName),
                    "SearchFuzzyLevel=" + SearchFuzzyLevel,
                    "SearchInMeta=" + SearchInMeta,
                    "SearchInPaths=" + SearchInPaths,
                    "SearchInDesc=" + SearchInDesc,
                    "SearchInStart=" + SearchInStart,
                    "SearchBoxFontSize=" + SearchBoxFontSize,
                    "SearchBoxFontColor=" + (SearchBoxFontColor == null ? "" : SearchBoxFontColor),
                    "SearchBoxFontName=" + (string.IsNullOrEmpty(SearchBoxFontName) ? "Segoe UI" : SearchBoxFontName),
                    "SearchResultsFontSize=" + SearchResultsFontSize,
                    "SearchResultsFontColor=" + (SearchResultsFontColor == null ? "" : SearchResultsFontColor),
                    "SearchResultsFontName=" + (string.IsNullOrEmpty(SearchResultsFontName) ? "Segoe UI" : SearchResultsFontName),
                    "SearchPastResultsLimit=" + SearchPastResultsLimit,
                    "SearchRegularResultsLimit=" + SearchRegularResultsLimit,
                    "GridTransparency=" + GridTransparency,
                    "AuraTransparency=" + AuraTransparency,
                    "ActiveTabHighlight=" + ActiveTabHighlight,
                    "GridColumns=" + GridColumns,
                    "GridRows=" + GridRows,
                    "GridExtraRows=" + GridExtraRows,
                    "DefaultItemSize=" + DefaultItemSize,
                    "IsLightTheme=" + IsLightTheme,
                    "IconScale=" + IconScale,
                    "FontItemsSize=" + FontItemsSize,
                    "FontItemsColor=" + (FontItemsColor == null ? "" : FontItemsColor),
                    "FontItemsName=" + (FontItemsName == null ? "" : FontItemsName),
                    "FontTabsSize=" + FontTabsSize,
                    "FontTabsColor=" + (FontTabsColor == null ? "" : FontTabsColor),
                    "FontTabsName=" + (FontTabsName == null ? "" : FontTabsName),
                    "FontUiSize=" + FontUiSize,
                    "FontUiColor=" + (FontUiColor == null ? "" : FontUiColor),
                    "FontUiName=" + (FontUiName == null ? "" : FontUiName),
                    "FontGroupsSize=" + FontGroupsSize,
                    "FontGroupsColor=" + (FontGroupsColor == null ? "" : FontGroupsColor),
                    "FontGroupsName=" + (FontGroupsName == null ? "Segoe UI" : FontGroupsName),
                    "FontGroupsStyle=" + FontGroupsStyle,
                    "FontGroupsAlign=" + FontGroupsAlign,
                    "GroupDefaultBgColor=" + (GroupDefaultBgColor == null ? "" : GroupDefaultBgColor),
                    "GroupDefaultBgTransparency=" + GroupDefaultBgTransparency,
                    "GroupDefaultBorderWidth=" + GroupDefaultBorderWidth,
                    "GroupDefaultCornerRadius=" + GroupDefaultCornerRadius,
                    "GroupDefaultCoverTiles=" + GroupDefaultCoverTiles,
                    "HideGroupCreateHint=" + HideGroupCreateHint,
                    "BackupDays=" + BackupDays,
                    "LastBackupDate=" + (LastBackupDate == null ? "" : LastBackupDate),
                    "StartMenuSyncHours=" + StartMenuSyncHours,
                    "LastSyncDate=" + (LastSyncDate == null ? "" : LastSyncDate),
                    "SearchSaveHistory=" + SearchSaveHistory,
                    "HotkeyWin=" + HotkeyWin,
                    "HotkeyStartClick=" + HotkeyStartClick,
                    "TilesOpenByDoubleClick=" + TilesOpenByDoubleClick,
                    "SearchOpenByDoubleClick=" + SearchOpenByDoubleClick,
                    "SkinName=" + (SkinName == null ? "" : SkinName),
                    "FirstRunDone=" + FirstRunDone,
                    "UpdateCheckEnabled=" + UpdateCheckEnabled,
                    "UpdateCheckDays=" + UpdateCheckDays,
                    "UpdateAutoInstall=" + UpdateAutoInstall,
                    "LastUpdateCheck=" + (LastUpdateCheck == null ? "" : LastUpdateCheck),
                    "LabelTwoRows=" + LabelTwoRows,
                    "LabelTrimShortcut=" + LabelTrimShortcut,
                    "LabelTrimExtension=" + LabelTrimExtension,
                    "LabelCtrlFullNames=" + LabelCtrlFullNames,
                    "LabelAlign2Rows=" + LabelAlign2Rows,
                    "ShowHelpButton=" + ShowHelpButton,
                    "CollapseOnTileClick=" + CollapseOnTileClick,
                    "AlwaysOpenAtSavedPos=" + AlwaysOpenAtSavedPos
                };
                new IniFile(path).WriteSection("Settings", lines.ToArray());
            }
            catch (Exception ex)
            {
                AppLog.Write("Settings.Save", ex);
            }
        }
    }
}
