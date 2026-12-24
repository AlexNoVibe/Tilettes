using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WinPanel.Tests
{
    public static class Tests_ExtraHardening
    {
        public static int RunAll(string filter)
        {
            int ran = 0;
            if (Runner.Group(filter, "TestBackupManagerRunAndRestore", TestBackupManagerRunAndRestore)) ran++;
            if (Runner.Group(filter, "TestFolderMigrationRebase", TestFolderMigrationRebase)) ran++;
            if (Runner.Group(filter, "TestMainFormPlaceAndEnsureTabFits", TestMainFormPlaceAndEnsureTabFits)) ran++;
            if (Runner.Group(filter, "TestMiniExplorerTabs", TestMiniExplorerTabs)) ran++;
            return ran;
        }

        private static void TestBackupManagerRunAndRestore()
        {
            string prevBase = BackupManager.BaseDirOverride;
            string srcDir = Path.Combine(Runner.tempDir, "bm_src");
            string dstDir = Path.Combine(Runner.tempDir, "bm_dst");
            Directory.CreateDirectory(Path.Combine(srcDir, "ico", "sub"));
            Directory.CreateDirectory(dstDir);

            try
            {
                File.WriteAllText(Path.Combine(srcDir, "settings.ini"), "[Settings]\r\nLanguage=ru\r\n");
                File.WriteAllText(Path.Combine(srcDir, "records.xml"), "<Records><Tabs /></Records>");
                File.WriteAllText(Path.Combine(srcDir, "bookmarks.xml"), "<Bookmarks />");
                File.WriteAllText(Path.Combine(srcDir, "filetypes.xml"), "<FileTypes />");
                File.WriteAllText(Path.Combine(srcDir, "searchHistory.xml"), "<History />");
                File.WriteAllText(Path.Combine(srcDir, "ico", "custom.png"), "PNG_DATA_1");
                File.WriteAllText(Path.Combine(srcDir, "ico", "sub", "link.ico"), "ICO_DATA_2");

                BackupManager.BaseDirOverride = srcDir;
                Settings s = new Settings();
                string zipPath = BackupManager.RunBackup(null, s, BackupNotify.None);
                Runner.Check("BackupManager: RunBackup returns zip path",
                    !string.IsNullOrEmpty(zipPath) && File.Exists(zipPath),
                    zipPath ?? "null");
                Runner.Check("BackupManager: zip stored under override autoBackup",
                    zipPath != null && zipPath.StartsWith(Path.Combine(srcDir, "autoBackup"), StringComparison.OrdinalIgnoreCase),
                    zipPath ?? "null");
                Runner.Check("BackupManager: LastBackupDate updated",
                    !string.IsNullOrEmpty(s.LastBackupDate), "");
                Runner.CheckEq("BackupManager: ValidateBackupZip accepts backup",
                    null, BackupManager.ValidateBackupZip(zipPath));

                List<string> backups = BackupManager.ListBackups();
                Runner.Check("BackupManager: ListBackups finds created archive",
                    backups.Count == 1, "count=" + backups.Count);

                // Restore into clean destination directory.
                BackupManager.BaseDirOverride = dstDir;
                int restored;
                string err = BackupManager.RestoreZip(zipPath, out restored);
                Runner.CheckEq("BackupManager: RestoreZip succeeds", null, err);
                Runner.Check("BackupManager: restored expected files",
                    restored >= 7, "restored=" + restored);
                Runner.Check("BackupManager: settings.ini restored",
                    File.Exists(Path.Combine(dstDir, "settings.ini")), "");
                Runner.CheckEq("BackupManager: ico/custom.png content",
                    "PNG_DATA_1", File.ReadAllText(Path.Combine(dstDir, "ico", "custom.png")));
                Runner.CheckEq("BackupManager: ico/sub/link.ico content",
                    "ICO_DATA_2", File.ReadAllText(Path.Combine(dstDir, "ico", "sub", "link.ico")));

                // Security check: exe files and ../ traversal must be skipped.
                string craftDir = Path.Combine(Runner.tempDir, "bm_craft");
                string safeDst = Path.Combine(Runner.tempDir, "bm_safe_parent", "app");
                string escapeFile = Path.Combine(Runner.tempDir, "bm_safe_parent", "escape.txt");
                Directory.CreateDirectory(craftDir);
                Directory.CreateDirectory(safeDst);
                string fakeSettings = Path.Combine(craftDir, "settings.ini");
                string fakeExe1 = Path.Combine(craftDir, "Tilettes.exe");
                string fakeExe2 = Path.Combine(craftDir, "WinPanel.exe");
                string fakeEsc = Path.Combine(craftDir, "escape.txt");
                File.WriteAllText(fakeSettings, "[Settings]\r\nLanguage=en\r\n");
                File.WriteAllText(fakeExe1, "BAD_EXE_1");
                File.WriteAllText(fakeExe2, "BAD_EXE_2");
                File.WriteAllText(fakeEsc, "ESCAPED");

                string evilZip = Path.Combine(Runner.tempDir, "bm_evil.zip");
                var pairs = new List<KeyValuePair<string, string>>();
                pairs.Add(new KeyValuePair<string, string>("settings.ini", fakeSettings));
                pairs.Add(new KeyValuePair<string, string>("Tilettes.exe", fakeExe1));
                pairs.Add(new KeyValuePair<string, string>("WinPanel.exe", fakeExe2));
                pairs.Add(new KeyValuePair<string, string>("../escape.txt", fakeEsc));
                Runner.Check("BackupManager: craft zip created", ZipWriter.Create(evilZip, pairs), evilZip);

                BackupManager.BaseDirOverride = safeDst;
                int safeRestored;
                string safeErr = BackupManager.RestoreZip(evilZip, out safeRestored);
                Runner.CheckEq("BackupManager: safe restore succeeds", null, safeErr);
                Runner.Check("BackupManager: only settings.ini restored",
                    safeRestored == 1, "restored=" + safeRestored);
                Runner.Check("BackupManager: skips Tilettes.exe",
                    !File.Exists(Path.Combine(safeDst, "Tilettes.exe")), "");
                Runner.Check("BackupManager: skips WinPanel.exe",
                    !File.Exists(Path.Combine(safeDst, "WinPanel.exe")), "");
                Runner.Check("BackupManager: blocks ../ path traversal",
                    !File.Exists(escapeFile), escapeFile);
            }
            finally
            {
                BackupManager.BaseDirOverride = prevBase;
            }
        }

        private static void TestFolderMigrationRebase()
        {
            string prevBase = FolderMigration.BaseDirOverride;
            string migDir = Path.Combine(Runner.tempDir, "mig_$new");
            Directory.CreateDirectory(migDir);

            try
            {
                FolderMigration.BaseDirOverride = migDir;
                string iniPath = Path.Combine(migDir, "settings.ini");
                string recPath = Path.Combine(migDir, "records.xml");
                string ftPath = Path.Combine(migDir, "filetypes.xml");
                string bmPath = Path.Combine(migDir, "bookmarks.xml");

                // 1. First run: seeds InstallDir in [Meta] without rewriting data files.
                FolderMigration.RebaseIfNeeded();
                string saved = new IniFile(iniPath).Read("InstallDir", "Meta");
                Runner.CheckEq("FolderMigration: first run stores InstallDir",
                    migDir + "\\", saved);

                // 2. Moved folder with mixed-case old paths + external path + '$' in new path.
                new IniFile(iniPath).Write("InstallDir", @"D:\OldTilettes\", "Meta");
                File.WriteAllText(recPath,
                    "<R><I>D:\\OldTilettes\\ico\\a.png</I><I>d:\\oldtilettes\\ico\\b.png</I><E>C:\\Program Files\\App\\app.exe</E></R>",
                    Encoding.UTF8);
                File.WriteAllText(ftPath, "<F>D:\\OldTilettes\\ico\\ext.ico</F>", Encoding.UTF8);
                File.WriteAllText(bmPath, "<B>D:\\OldTilettes\\docs</B>", Encoding.UTF8);

                FolderMigration.RebaseIfNeeded();
                string recAfter = File.ReadAllText(recPath, Encoding.UTF8);
                string ftAfter = File.ReadAllText(ftPath, Encoding.UTF8);
                string bmAfter = File.ReadAllText(bmPath, Encoding.UTF8);

                Runner.Check("FolderMigration: rebases exact-case path with $",
                    recAfter.IndexOf(migDir + "\\ico\\a.png", StringComparison.Ordinal) >= 0,
                    recAfter);
                Runner.Check("FolderMigration: rebases case-insensitive path",
                    recAfter.IndexOf(migDir + "\\ico\\b.png", StringComparison.Ordinal) >= 0,
                    recAfter);
                Runner.Check("FolderMigration: preserves external absolute path",
                    recAfter.IndexOf(@"C:\Program Files\App\app.exe", StringComparison.Ordinal) >= 0,
                    recAfter);
                Runner.Check("FolderMigration: rebases filetypes.xml",
                    ftAfter.IndexOf(migDir + "\\ico\\ext.ico", StringComparison.Ordinal) >= 0,
                    ftAfter);
                Runner.Check("FolderMigration: rebases bookmarks.xml",
                    bmAfter.IndexOf(migDir + "\\docs", StringComparison.Ordinal) >= 0,
                    bmAfter);
                Runner.CheckEq("FolderMigration: updates InstallDir after move",
                    migDir + "\\", new IniFile(iniPath).Read("InstallDir", "Meta"));
            }
            finally
            {
                FolderMigration.BaseDirOverride = prevBase;
            }
        }

        private static void TestMainFormPlaceAndEnsureTabFits()
        {
            MainForm mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            Settings st = new Settings();
            st.GridColumns = 2;
            st.GridRows = 4;
            st.GridExtraRows = 0;

            FieldInfo fiSettings = typeof(MainForm).GetField("settings",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Runner.Check("MainForm: settings field exists", fiSettings != null, "");
            fiSettings.SetValue(mf, st);

            MethodInfo miPlace = typeof(MainForm).GetMethod("PlaceInGrid",
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new Type[] { typeof(List<ShortcutItem>), typeof(ShortcutItem), typeof(int), typeof(int), typeof(int), typeof(int) },
                null);
            Runner.Check("MainForm: PlaceInGrid exists", miPlace != null, "");

            // PlaceInGrid: preferred slot, collision shift, and overflow beyond rows.
            var list = new List<ShortcutItem>();
            var a = new ShortcutItem { Name = "A", Size = 1, GridX = -1, GridY = -1 };
            miPlace.Invoke(mf, new object[] { list, a, 1, 1, 2, 2 });
            list.Add(a);
            Runner.Check("PlaceInGrid: honors preferred cell", a.GridX == 1 && a.GridY == 1,
                "(" + a.GridX + "," + a.GridY + ")");

            var b = new ShortcutItem { Name = "B", Size = 1, GridX = -1, GridY = -1 };
            miPlace.Invoke(mf, new object[] { list, b, 1, 1, 2, 2 });
            list.Add(b);
            Runner.Check("PlaceInGrid: shifts colliding item", !(b.GridX == 1 && b.GridY == 1) && b.GridX >= 0 && b.GridY >= 0,
                "(" + b.GridX + "," + b.GridY + ")");

            // Fill remaining visible cells of 2x2 grid, then place a 5th item beyond fold.
            var c = new ShortcutItem { Name = "C", Size = 1, GridX = -1, GridY = -1 };
            miPlace.Invoke(mf, new object[] { list, c, 0, 0, 2, 2 });
            list.Add(c);
            var d = new ShortcutItem { Name = "D", Size = 1, GridX = -1, GridY = -1 };
            miPlace.Invoke(mf, new object[] { list, d, 0, 0, 2, 2 });
            list.Add(d);
            var e = new ShortcutItem { Name = "E", Size = 1, GridX = -1, GridY = -1 };
            miPlace.Invoke(mf, new object[] { list, e, 0, 0, 2, 2 });
            Runner.Check("PlaceInGrid: places overflowing item below fold", e.GridX >= 0 && e.GridY >= 2,
                "(" + e.GridX + "," + e.GridY + ")");

            // EnsureTabFits: non-grid & Start tab ignored.
            var nonGrid = new TabData { Name = "List", IsGridLayout = false };
            Runner.Check("EnsureTabFits: ignores non-grid tab", !mf.EnsureTabFits(nonGrid), "");
            var startTab = new TabData { Name = "Start", IsGridLayout = true, Kind = StartMenuSync.TabKind };
            Runner.Check("EnsureTabFits: ignores Start tab", !mf.EnsureTabFits(startTab), "");

            // EnsureTabFits: overflow packing (usableRows = 4 - 2 = 2, cols = 2 => capacity 4).
            var tab = new TabData { Name = "Main", IsGridLayout = true };
            for (int i = 0; i < 6; i++)
            {
                tab.Items.Add(new ShortcutItem
                {
                    Name = "Item" + i,
                    Size = 1,
                    GridX = i % 2,
                    GridY = i / 2
                });
            }
            bool packed = mf.EnsureTabFits(tab);
            Runner.Check("EnsureTabFits: reports layout change on overflow", packed, "");
            ShortcutItem overflow = null;
            foreach (var it in tab.Items)
                if (it.IsFolder && it.Src == "auto:overflow") { overflow = it; break; }
            Runner.Check("EnsureTabFits: creates overflow folder", overflow != null, "");
            Runner.Check("EnsureTabFits: evicts excess items into overflow",
                overflow != null && overflow.Children != null && overflow.Children.Count == 2,
                "children=" + (overflow == null || overflow.Children == null ? -1 : overflow.Children.Count));
            Runner.Check("EnsureTabFits: places overflow folder inside grid",
                overflow != null && overflow.GridX >= 0 && overflow.GridY >= 0 && overflow.GridY < st.GridRows,
                overflow == null ? "null" : "(" + overflow.GridX + "," + overflow.GridY + ")");

            // EnsureTabFits: grow grid back -> unpacks overflow folder completely.
            st.GridRows = 8;
            bool unpacked = mf.EnsureTabFits(tab);
            Runner.Check("EnsureTabFits: reports layout change on unpack", unpacked, "");
            bool stillHasOverflow = false;
            foreach (var it in tab.Items)
                if (it.IsFolder && it.Src == "auto:overflow") stillHasOverflow = true;
            Runner.Check("EnsureTabFits: removes overflow folder after unpack", !stillHasOverflow, "");
            Runner.Check("EnsureTabFits: restores all 6 items", tab.Items.Count == 6,
                "count=" + tab.Items.Count);
        }

        private static object GetPrivateField(object target, string name)
        {
            FieldInfo fi = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) throw new MissingFieldException(target.GetType().Name, name);
            return fi.GetValue(target);
        }

        private static object CallPrivate(object target, string name, Type[] sig, object[] args)
        {
            MethodInfo mi = target.GetType().GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic, null, sig, null);
            if (mi == null) throw new MissingMethodException(target.GetType().Name, name);
            return mi.Invoke(target, args);
        }

        private static void TestMiniExplorerTabs()
        {
            Exception caught = null;
            var t = new Thread(delegate()
            {
                string savedLang = Loc.Lang;
                try
                {
                    Loc.Lang = "en";
                    string dirA = Path.Combine(Runner.tempDir, "tabs_a");
                    string dirASub = Path.Combine(dirA, "sub");
                    string dirB = Path.Combine(Runner.tempDir, "tabs_b");
                    string dirC = Path.Combine(Runner.tempDir, "tabs_c");
                    Directory.CreateDirectory(dirASub);
                    Directory.CreateDirectory(dirB);
                    Directory.CreateDirectory(dirC);

                    Settings st = new Settings();
                    string stPath = Path.Combine(Runner.tempDir, "tabs_settings.ini");
                    using (var form = new MiniExplorerForm(dirA, st, stPath))
                    {
                        form.CreateControl();
                        form.PerformLayout();

                        var tabs = (System.Collections.IList)GetPrivateField(form, "tabs");
                        Button btnBack = (Button)GetPrivateField(form, "btnBack");
                        Type[] strSig = new Type[] { typeof(string) };

                        Runner.Check("MiniTabs: starts with 1 tab at dirA",
                            tabs.Count == 1 && string.Equals((string)GetPrivateField(form, "currentPath"), dirA, StringComparison.OrdinalIgnoreCase),
                            "count=" + tabs.Count);

                        CallPrivate(form, "NewTab", strSig, new object[] { dirB });
                        Runner.Check("MiniTabs: NewTab dirB creates tab 2",
                            tabs.Count == 2 && string.Equals((string)GetPrivateField(form, "currentPath"), dirB, StringComparison.OrdinalIgnoreCase),
                            "count=" + tabs.Count + " cur=" + GetPrivateField(form, "currentPath"));

                        CallPrivate(form, "NewTab", strSig, new object[] { dirC });
                        Runner.Check("MiniTabs: NewTab dirC creates tab 3",
                            tabs.Count == 3 && string.Equals((string)GetPrivateField(form, "currentPath"), dirC, StringComparison.OrdinalIgnoreCase),
                            "count=" + tabs.Count);

                        object tab0 = tabs[0];
                        object tab1 = tabs[1];
                        Type tabType = tab0.GetType();
                        MethodInfo miActivate = form.GetType().GetMethod("ActivateTab",
                            BindingFlags.Instance | BindingFlags.NonPublic, null, new Type[] { tabType }, null);
                        MethodInfo miClose = form.GetType().GetMethod("CloseTab",
                            BindingFlags.Instance | BindingFlags.NonPublic, null, new Type[] { tabType }, null);

                        miActivate.Invoke(form, new object[] { tab0 });
                        Runner.CheckEq("MiniTabs: ActivateTab restores dirA",
                            dirA, (string)GetPrivateField(form, "currentPath"));

                        CallPrivate(form, "Navigate", strSig, new object[] { dirASub });
                        miActivate.Invoke(form, new object[] { tab1 });
                        Runner.CheckEq("MiniTabs: tab1 remains at dirB",
                            dirB, (string)GetPrivateField(form, "currentPath"));

                        miActivate.Invoke(form, new object[] { tab0 });
                        Runner.CheckEq("MiniTabs: tab0 keeps navigated dirASub",
                            dirASub, (string)GetPrivateField(form, "currentPath"));
                        Runner.Check("MiniTabs: tab0 keeps its back history", btnBack.Enabled, "");

                        miClose.Invoke(form, new object[] { tab0 });
                        Runner.Check("MiniTabs: CloseTab drops count to 2 and activates neighbor",
                            tabs.Count == 2 && string.Equals((string)GetPrivateField(form, "currentPath"), dirB, StringComparison.OrdinalIgnoreCase),
                            "count=" + tabs.Count + " cur=" + GetPrivateField(form, "currentPath"));
                    }
                }
                catch (Exception ex) { caught = ex; }
                finally { Loc.Lang = savedLang; }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            bool joined = t.Join(30000);
            Runner.Check("MiniTabs: STA thread completed", joined, "");
            if (caught != null) Runner.Check("MiniTabs: unexpected exception", false, caught.ToString());
        }
    }
}
