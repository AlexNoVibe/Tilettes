using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WinPanel.Tests
{
    public static class Tests_OptimizationGuards
    {
        public static int RunAll(string filter)
        {
            int ran = 0;
            if (Runner.Group(filter, "TestRecordsGoldenXml", TestRecordsGoldenXml)) ran++;
            if (Runner.Group(filter, "TestSettingsEncodingAndEdgeCases", TestSettingsEncodingAndEdgeCases)) ran++;
            if (Runner.Group(filter, "TestZipEdgeCasesAndCorruption", TestZipEdgeCasesAndCorruption)) ran++;
            if (Runner.Group(filter, "TestConsoleEdgeCases", TestConsoleEdgeCases)) ran++;
            if (Runner.Group(filter, "TestSearchCoreAndHistoryGuards", TestSearchCoreAndHistoryGuards)) ran++;
            if (Runner.Group(filter, "TestGridLargeTilesAndIdempotence", TestGridLargeTilesAndIdempotence)) ran++;
            if (Runner.Group(filter, "TestFileTypesWildcardPriority", TestFileTypesWildcardPriority)) ran++;
            if (Runner.Group(filter, "TestGridMetricsAndDragCancel", TestGridMetricsAndDragCancel)) ran++;
            if (Runner.Group(filter, "TestIconTransparencyAndDownscale", TestIconTransparencyAndDownscale)) ran++;
            if (Runner.Group(filter, "TestSearchListFontSafety", TestSearchListFontSafety)) ran++;
            if (Runner.Group(filter, "TestMarkGridOccExact", TestMarkGridOccExact)) ran++;
            if (Runner.Group(filter, "TestActivateStartupTabClearsSearch", TestActivateStartupTabClearsSearch)) ran++;
            if (Runner.Group(filter, "TestIconExtractorConcurrentStaAndMta", TestIconExtractorConcurrentStaAndMta)) ran++;
            if (Runner.Group(filter, "TestTrimFolderComposeRejectsBlankAndSpecks", TestTrimFolderComposeRejectsBlankAndSpecks)) ran++;
            if (Runner.Group(filter, "TestUwpAppsAamErrorClassification", TestUwpAppsAamErrorClassification)) ran++;
            if (Runner.Group(filter, "TestIconFailRetryMinutes", TestIconFailRetryMinutes)) ran++;
            if (Runner.Group(filter, "TestIconCacheByteBudgetAndRefCount", TestIconCacheByteBudgetAndRefCount)) ran++;
            if (Runner.Group(filter, "TestCacheFileForKeyAndBuffers", TestCacheFileForKeyAndBuffers)) ran++;
            if (Runner.Group(filter, "TestZipWriterSkipsDeflateForMedia", TestZipWriterSkipsDeflateForMedia)) ran++;
            if (Runner.Group(filter, "TestIsMediaFileAndVirtualPaths", TestIsMediaFileAndVirtualPaths)) ran++;
            if (Runner.Group(filter, "TestTextCachePartialEviction", TestTextCachePartialEviction)) ran++;
            if (Runner.Group(filter, "TestGroupCacheVersionAndDisposeTree", TestGroupCacheVersionAndDisposeTree)) ran++;
            if (Runner.Group(filter, "TestSharedDrawAndCloneConcurrency", TestSharedDrawAndCloneConcurrency)) ran++;
            if (Runner.Group(filter, "TestDrawFitSharpAtRest", TestDrawFitSharpAtRest)) ran++;
            if (Runner.Group(filter, "TestOpenContainingFolderModeSettingsAndResolve", TestOpenContainingFolderModeSettingsAndResolve)) ran++;
            if (Runner.Group(filter, "TestLnkDetailsArgumentsAndChainSteps", TestLnkDetailsArgumentsAndChainSteps)) ran++;
            if (Runner.Group(filter, "TestMovedGroupOriginAndPopupColumns", TestMovedGroupOriginAndPopupColumns)) ran++;
            if (Runner.Group(filter, "TestIsWindowCoveringMonitor", TestIsWindowCoveringMonitor)) ran++;
            if (Runner.Group(filter, "TestSearchFontsAndPopupColsSettingsRoundTrip", TestSearchFontsAndPopupColsSettingsRoundTrip)) ran++;
            if (Runner.Group(filter, "TestCopyItemsAndGroupToTab", TestCopyItemsAndGroupToTab)) ran++;
            if (Runner.Group(filter, "TestDeleteGroupOptions", TestDeleteGroupOptions)) ran++;
            return ran;
        }

        // Optional non-failing baseline benchmark invoked by run-tests.ps1 -Bench.
        public static void RunBench()
        {
            string benchDir = Path.Combine(Path.GetTempPath(), "tilettes_bench_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(benchDir);
            string prevLog = AppLog.OverridePath;
            string prevBm = MiniExplorerForm.BookmarksPathOverride;
            AppLog.OverridePath = Path.Combine(benchDir, "bench_log.txt");
            MiniExplorerForm.BookmarksPathOverride = Path.Combine(benchDir, "bench_bookmarks.xml");
            try
            {
                // 1) Records Save/Load (300 items across 3 tabs)
                var rec = new Records();
                for (int t = 0; t < 3; t++)
                {
                    var tab = new TabData { Name = "Tab" + t, IsGridLayout = true, Row = t };
                    for (int i = 0; i < 100; i++)
                    {
                        tab.Items.Add(new ShortcutItem
                        {
                            Name = "Item " + t + "_" + i,
                            Path = @"C:\Apps\Tool" + i + ".exe",
                            GridX = i % 16,
                            GridY = i / 16,
                            Size = 1,
                            ShortDescription = "Description for benchmark item " + i
                        });
                    }
                    rec.Tabs.Add(tab);
                }
                string recPath = Path.Combine(benchDir, "bench_records.xml");
                Stopwatch sw = Stopwatch.StartNew();
                rec.Save(recPath);
                long recSaveMs = sw.ElapsedMilliseconds;
                sw.Restart();
                Records.Load(recPath);
                long recLoadMs = sw.ElapsedMilliseconds;
                Console.WriteLine("  [bench] Records Save (300 items): " + recSaveMs + " ms, Load: " + recLoadMs + " ms");

                // 2) Settings Load x20
                string iniPath = Path.Combine(benchDir, "bench_settings.ini");
                new Settings().Save(iniPath);
                sw.Restart();
                for (int i = 0; i < 20; i++) Settings.Load(iniPath);
                sw.Stop();
                Console.WriteLine("  [bench] Settings.Load x20: " + sw.ElapsedMilliseconds + " ms");

                // 3) ZipWriter + ZipReader List/Extract (120 files)
                string zSrc = Path.Combine(benchDir, "zsrc");
                string zDst = Path.Combine(benchDir, "zdst");
                Directory.CreateDirectory(zSrc);
                var pairs = new List<KeyValuePair<string, string>>();
                byte[] payload = Encoding.UTF8.GetBytes(new string('A', 4096));
                for (int i = 0; i < 120; i++)
                {
                    string f = Path.Combine(zSrc, "f_" + i + ".dat");
                    File.WriteAllBytes(f, payload);
                    pairs.Add(new KeyValuePair<string, string>("sub/f_" + i + ".dat", f));
                }
                string zPath = Path.Combine(benchDir, "bench.zip");
                sw.Restart();
                ZipWriter.Create(zPath, pairs);
                long zWriteMs = sw.ElapsedMilliseconds;
                sw.Restart();
                var entries = ZipReader.List(zPath);
                foreach (var e in entries) ZipReader.Extract(zPath, e, Path.Combine(zDst, e.Name.Replace('/', '\\')));
                long zReadMs = sw.ElapsedMilliseconds;
                Console.WriteLine("  [bench] Zip (120x4KB) Create: " + zWriteMs + " ms, List+Extract: " + zReadMs + " ms");

                // 4) SearchCore.Run (1500 items x 20 queries)
                var items = new List<SearchItem>(1500);
                for (int i = 0; i < 1500; i++)
                {
                    string nm = "Application_" + i + "_ProjectTool.exe";
                    string low = nm.ToLowerInvariant();
                    ulong ma, mb;
                    SearchCore.MakeMask(low, out ma, out mb);
                    items.Add(new SearchItem { Name = nm, NameLower = low, FullPath = @"C:\Apps\" + nm, MaskA = ma, MaskB = mb });
                }
                string[] queries = new string[] { "proj", "tool", "app_5", "ptool", "999" };
                sw.Restart();
                for (int r = 0; r < 4; r++)
                    foreach (string q in queries) SearchCore.Run(q, items, 50);
                sw.Stop();
                Console.WriteLine("  [bench] SearchCore.Run (1500 items x 20 queries): " + sw.ElapsedMilliseconds + " ms");

                // 5) MiniExplorer streaming console (200 lines)
                long conMs = -1;
                string savedLang = Loc.Lang;
                var sta = new Thread(delegate()
                {
                    try
                    {
                        Loc.Lang = "en";
                        using (var f = new MiniExplorerForm(benchDir, new Settings(), iniPath))
                        {
                            f.CreateControl();
                            f.PerformLayout();
                            var mi = f.GetType().GetMethod("AppendConsole",
                                BindingFlags.Instance | BindingFlags.NonPublic, null,
                                new Type[] { typeof(string), typeof(Color), typeof(int) }, null);
                            Stopwatch csw = Stopwatch.StartNew();
                            for (int i = 0; i < 200; i++)
                                mi.Invoke(f, new object[] { "ROW " + (i % 5) + "   CPU " + i + "%   MEM 128MB", Color.White, 2 });
                            csw.Stop();
                            conMs = csw.ElapsedMilliseconds;
                        }
                    }
                    finally { Loc.Lang = savedLang; }
                });
                sta.IsBackground = true;
                sta.SetApartmentState(ApartmentState.STA);
                sta.Start();
                bool benchJoined = sta.Join(30000);
                if (!benchJoined)
                    Console.WriteLine("  [bench] MiniExplorer AppendConsole: TIMEOUT (>30s)");
                else
                    Console.WriteLine("  [bench] MiniExplorer AppendConsole (200 streaming lines): " + conMs + " ms");
            }
            finally
            {
                AppLog.OverridePath = prevLog;
                MiniExplorerForm.BookmarksPathOverride = prevBm;
                try { if (Directory.Exists(benchDir)) Directory.Delete(benchDir, true); } catch { }
            }
        }

        // Guard #19: golden XML round-trip for Records before replacing XmlSerializer.
        private static void TestRecordsGoldenXml()
        {
            var rec = new Records();

            // Tab 1: full metadata, 3-level nested children, special XML chars, GridX=-1, Src, TileGroup
            var t1 = new TabData
            {
                Name = "Рабочая & <тест> \"1\" 'ok'",
                IsGridLayout = true,
                Row = 2,
                Kind = "normal",
                TabColor = "112233",
                TabAlpha = 180,
                BgColor = "445566",
                BgAlpha = 90
            };
            var g = new TileGroup
            {
                Name = "Группа <A & B>",
                X = 1, Y = 2, W = 6, H = 4,
                FixedW = 6, FixedH = 0,
                BgColor = "AABBCC", BgAlpha = 120,
                BorderWidth = 2, CornerRadius = 8,
                KeepTileBg = true,
                FontName = "Segoe UI", FontSize = 11,
                FontStyle = "Bold", FontAlign = "Center", FontColor = "FFFFFF"
            };
            t1.EnsureGroups().Add(g);

            var leaf = new ShortcutItem
            {
                Name = "Лист & 日本語 <x>",
                Path = @"C:\Dir & Name\app.exe",
                X = 10, Y = 20, GridX = -1, GridY = -1, Size = 3,
                IsFolder = false,
                CustomIconPath = @"C:\ico\leaf.png",
                ShortDescription = "desc \"quoted\" 'apos' & <tag>",
                Src = "file:C:\\Start\\app.lnk",
                IsUwp = true,
                AuraColor = "FF00AA",
                AuraAlpha = 200
            };
            var lvl2 = new ShortcutItem { Name = "Folder L2", IsFolder = true, Size = 1 };
            lvl2.Children.Add(leaf);
            var lvl1 = new ShortcutItem { Name = "Folder L1", IsFolder = true, Size = 2, GridX = 0, GridY = 0 };
            lvl1.Children.Add(lvl2);
            t1.Items.Add(lvl1);
            rec.Tabs.Add(t1);

            // Tab 2: Groups intentionally left null (legacy records contract).
            var t2 = new TabData { Name = "Legacy", IsGridLayout = false, Row = 0, Groups = null };
            rec.Tabs.Add(t2);

            string xmlPath = Path.Combine(Runner.tempDir, "golden_records.xml");
            rec.Save(xmlPath);
            Records back = Records.Load(xmlPath);

            Runner.Check("GoldenXml: 2 tabs loaded", back != null && back.Tabs.Count == 2, "");
            if (back != null && back.Tabs.Count == 2)
            {
                TabData bt1 = back.Tabs[0];
                Runner.CheckEq("GoldenXml: tab1 name special chars", t1.Name, bt1.Name);
                Runner.Check("GoldenXml: tab1 row & colors",
                    bt1.IsGridLayout && bt1.Row == 2 && bt1.Kind == "normal" &&
                    bt1.TabColor == "112233" && bt1.TabAlpha == 180 &&
                    bt1.BgColor == "445566" && bt1.BgAlpha == 90, "");
                Runner.Check("GoldenXml: TileGroup preserved",
                    bt1.Groups != null && bt1.Groups.Count == 1 &&
                    bt1.Groups[0].Name == g.Name && bt1.Groups[0].FixedW == 6 &&
                    bt1.Groups[0].KeepTileBg && bt1.Groups[0].CornerRadius == 8 &&
                    bt1.Groups[0].FontAlign == "Center" && bt1.Groups[0].FontColor == "FFFFFF", "");

                ShortcutItem bLeaf = bt1.Items[0].Children[0].Children[0];
                Runner.CheckEq("GoldenXml: 3-level leaf name", leaf.Name, bLeaf.Name);
                Runner.CheckEq("GoldenXml: 3-level leaf path", leaf.Path, bLeaf.Path);
                Runner.CheckEq("GoldenXml: 3-level leaf custom icon", leaf.CustomIconPath, bLeaf.CustomIconPath);
                Runner.CheckEq("GoldenXml: 3-level leaf desc", leaf.ShortDescription, bLeaf.ShortDescription);
                Runner.CheckEq("GoldenXml: 3-level leaf Src", leaf.Src, bLeaf.Src);
                Runner.Check("GoldenXml: leaf GridX=-1, Size=3, Uwp, Aura",
                    bLeaf.GridX == -1 && bLeaf.GridY == -1 && bLeaf.Size == 3 &&
                    bLeaf.IsUwp && bLeaf.AuraColor == "FF00AA" && bLeaf.AuraAlpha == 200, "");
                Runner.Check("GoldenXml: legacy tab Groups null tolerated",
                    back.Tabs[1].EnsureGroups().Count == 0 && !back.Tabs[1].IsGridLayout, "");
            }

            // Unknown tags + UTF-8 BOM and no-BOM must load cleanly.
            string unknownXml =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" +
                "<Records><FutureRoot>ignored</FutureRoot><Tabs><TabData>" +
                "<Name>UnknownOK</Name><IsGridLayout>true</IsGridLayout><FutureTabField>123</FutureTabField>" +
                "<Items><ShortcutItem><Name>ItemX</Name><Size>1</Size><FutureItem>abc</FutureItem></ShortcutItem></Items>" +
                "</TabData></Tabs></Records>";
            string pBom = Path.Combine(Runner.tempDir, "rec_bom.xml");
            string pNoBom = Path.Combine(Runner.tempDir, "rec_nobom.xml");
            File.WriteAllText(pBom, unknownXml, new UTF8Encoding(true));
            File.WriteAllText(pNoBom, unknownXml, new UTF8Encoding(false));
            Records rBom = Records.Load(pBom);
            Records rNoBom = Records.Load(pNoBom);
            Runner.CheckEq("GoldenXml: unknown tags + UTF-8 BOM", "UnknownOK", rBom.Tabs[0].Name);
            Runner.CheckEq("GoldenXml: unknown tags + UTF-8 no BOM", "ItemX", rNoBom.Tabs[0].Items[0].Name);

            // Empty <Tabs /> returns default "Main" tab.
            string pEmpty = Path.Combine(Runner.tempDir, "rec_empty.xml");
            File.WriteAllText(pEmpty, "<Records><Tabs /></Records>", Encoding.UTF8);
            Records rEmpty = Records.Load(pEmpty);
            Runner.Check("GoldenXml: empty Tabs returns default Main",
                rEmpty.Tabs.Count == 1 && rEmpty.Tabs[0].Name == "Main", "");
        }

        // Guard #20 & #11: Settings encodings, special values, and section isolation.
        private static void TestSettingsEncodingAndEdgeCases()
        {
            string longArgs = "-NoExit -Command \"Set-Location -LiteralPath '" + new string('x', 190) + "'\"";
            string iniText =
                "; top comment\r\n" +
                "[Meta]\r\n" +
                "InstallDir=D:\\OldMeta\\\r\n" +
                "Language=ja\r\n" +
                "[Settings]\r\n" +
                "Language=ru\r\n" +
                "FolderOpenProgram=C:\\Папка\\tc.exe\r\n" +
                "FolderOpenPreset=\r\n" +
                "FolderConsole=" + longArgs + "\r\n" +
                "StartupWidth=1024\r\n";

            // UTF-16 LE BOM (classic WinAPI GetPrivateProfileString Unicode support)
            string pUtf16 = Path.Combine(Runner.tempDir, "st_utf16.ini");
            File.WriteAllText(pUtf16, iniText, Encoding.Unicode);
            Settings s16 = Settings.Load(pUtf16);
            Runner.CheckEq("Settings: UTF-16 LE ignores [Meta] Language", "ru", s16.Language);
            Runner.CheckEq("Settings: UTF-16 LE cyrillic path", @"C:\Папка\tc.exe", s16.FolderOpenProgram);
            Runner.CheckEq("Settings: UTF-16 LE empty key preserved", "", s16.FolderOpenPreset);
            Runner.CheckEq("Settings: UTF-16 LE value with '=' and length preserved", longArgs, s16.FolderConsole);
            Runner.Check("Settings: UTF-16 LE width parsed", s16.StartupWidth == 1024, "w=" + s16.StartupWidth);

            // ANSI (Encoding.Default) with ASCII keys
            string pAnsi = Path.Combine(Runner.tempDir, "st_ansi.ini");
            File.WriteAllText(pAnsi,
                "[Settings]\r\nLanguage=de\r\nFolderConsole=/K \"echo a=b\"\r\nStartupWidth=888\r\n",
                Encoding.Default);
            Settings sAnsi = Settings.Load(pAnsi);
            Runner.CheckEq("Settings: ANSI Language", "de", sAnsi.Language);
            Runner.CheckEq("Settings: ANSI '=' inside value", "/K \"echo a=b\"", sAnsi.FolderConsole);
            Runner.Check("Settings: ANSI width", sAnsi.StartupWidth == 888, "w=" + sAnsi.StartupWidth);

            // IniFile section isolation: [Meta] InstallDir does not bleed into [Settings].
            IniFile ini = new IniFile(pUtf16);
            Runner.CheckEq("IniFile: reads [Settings] Language", "ru", ini.Read("Language"));
            Runner.CheckEq("IniFile: [Meta] InstallDir absent in [Settings]", "", ini.Read("InstallDir"));
        }

        // Guard #12: large zip, 0-byte file, CRC corruption, truncation, ValidateBackupZip, overwrite restore.
        private static void TestZipEdgeCasesAndCorruption()
        {
            string srcDir = Path.Combine(Runner.tempDir, "zip_edge_src");
            string dstDir = Path.Combine(Runner.tempDir, "zip_edge_dst");
            Directory.CreateDirectory(srcDir);
            Directory.CreateDirectory(dstDir);

            var pairs = new List<KeyValuePair<string, string>>();
            var expected = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var rng = new Random(42);

            for (int i = 0; i < 120; i++)
            {
                string name = (i == 0) ? "empty_0.bin" :
                              (i == 1) ? "nested/файл_1.txt" :
                              (i % 2 == 0) ? "grp/rep_" + i + ".txt" : "grp/rnd_" + i + ".bin";
                byte[] data;
                if (i == 0) data = new byte[0];
                else if (i == 1) data = Encoding.UTF8.GetBytes("Кириллица внутри архива");
                else if (i % 2 == 0) data = Encoding.ASCII.GetBytes(new string((char)('A' + (i % 26)), 2048));
                else { data = new byte[512]; rng.NextBytes(data); }

                string full = Path.Combine(srcDir, "src_" + i + ".bin");
                File.WriteAllBytes(full, data);
                pairs.Add(new KeyValuePair<string, string>(name, full));
                expected[name] = data;
            }

            string zipPath = Path.Combine(Runner.tempDir, "zip_120.zip");
            Runner.Check("ZipEdge: create 120-entry archive", ZipWriter.Create(zipPath, pairs), zipPath);

            var entries = ZipReader.List(zipPath);
            Runner.Check("ZipEdge: list returns 120 entries", entries.Count == 120, "count=" + entries.Count);

            int mismatch = 0;
            foreach (var e in entries)
            {
                string outFile = Path.Combine(dstDir, e.Name.Replace('/', Path.DirectorySeparatorChar));
                ZipReader.Extract(zipPath, e, outFile);
                byte[] actual = File.ReadAllBytes(outFile);
                byte[] exp = expected[e.Name];
                if (actual.Length != exp.Length) { mismatch++; continue; }
                for (int k = 0; k < exp.Length; k++)
                    if (actual[k] != exp[k]) { mismatch++; break; }
            }
            Runner.Check("ZipEdge: all 120 files extracted byte-for-byte", mismatch == 0, "mismatch=" + mismatch);

            // Corrupt CRC in central directory -> Extract must throw IOException.
            byte[] raw = File.ReadAllBytes(zipPath);
            long eocd = ZipReader.FindEocd(raw);
            uint dirStart = BitConverter.ToUInt32(raw, (int)eocd + 16);
            string crcBadZip = Path.Combine(Runner.tempDir, "zip_bad_crc.zip");
            byte[] crcBuf = (byte[])raw.Clone();
            crcBuf[dirStart + 16] ^= 0xFF;
            File.WriteAllBytes(crcBadZip, crcBuf);
            var crcEntries = ZipReader.List(crcBadZip);
            bool crcThrew = false;
            try { ZipReader.Extract(crcBadZip, crcEntries[0], Path.Combine(dstDir, "should_fail.bin")); }
            catch (IOException) { crcThrew = true; }
            Runner.Check("ZipEdge: corrupted CRC throws IOException", crcThrew, "");

            // Truncated archive -> List must throw IOException.
            string truncZip = Path.Combine(Runner.tempDir, "zip_trunc.zip");
            byte[] truncBuf = new byte[Math.Max(0, raw.Length - 30)];
            Array.Copy(raw, truncBuf, truncBuf.Length);
            File.WriteAllBytes(truncZip, truncBuf);
            bool truncThrew = false;
            try { ZipReader.List(truncZip); }
            catch (IOException) { truncThrew = true; }
            Runner.Check("ZipEdge: truncated zip throws IOException", truncThrew, "");

            // ValidateBackupZip contracts.
            string fSet = Path.Combine(srcDir, "only_settings.ini");
            string fRec = Path.Combine(srcDir, "only_records.xml");
            string fFoo = Path.Combine(srcDir, "only_foo.txt");
            File.WriteAllText(fSet, "[Settings]\r\nLanguage=en\r\n");
            File.WriteAllText(fRec, "<Records><Tabs /></Records>");
            File.WriteAllText(fFoo, "not a backup");

            string zSet = Path.Combine(Runner.tempDir, "val_set.zip");
            string zRec = Path.Combine(Runner.tempDir, "val_rec.zip");
            string zFoo = Path.Combine(Runner.tempDir, "val_foo.zip");
            ZipWriter.Create(zSet, new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("settings.ini", fSet) });
            ZipWriter.Create(zRec, new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("records.xml", fRec) });
            ZipWriter.Create(zFoo, new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("foo.txt", fFoo) });

            Runner.CheckEq("BackupValidate: settings.ini only accepted", null, BackupManager.ValidateBackupZip(zSet));
            Runner.CheckEq("BackupValidate: records.xml only accepted", null, BackupManager.ValidateBackupZip(zRec));
            Runner.Check("BackupValidate: unrelated zip rejected", BackupManager.ValidateBackupZip(zFoo) != null, "");

            // RestoreZip overwrites existing file content cleanly.
            string prevBase = BackupManager.BaseDirOverride;
            string ovDir = Path.Combine(Runner.tempDir, "bm_overwrite");
            Directory.CreateDirectory(ovDir);
            File.WriteAllText(Path.Combine(ovDir, "settings.ini"), "[Settings]\r\nLanguage=ru\r\n");
            try
            {
                BackupManager.BaseDirOverride = ovDir;
                int cnt;
                string err = BackupManager.RestoreZip(zSet, out cnt);
                Runner.CheckEq("BackupRestore: overwrite succeeds", null, err);
                Runner.Check("BackupRestore: replaces old settings.ini",
                    File.ReadAllText(Path.Combine(ovDir, "settings.ini")).IndexOf("Language=en", StringComparison.Ordinal) >= 0, "");
            }
            finally { BackupManager.BaseDirOverride = prevBase; }
        }

        // Guard #27: console overwrite mode, x20 dedupe, grow/shrink table redraw, desync reset.
        private static void TestConsoleEdgeCases()
        {
            Exception caught = null;
            var t = new Thread(delegate()
            {
                string savedLang = Loc.Lang;
                try
                {
                    Loc.Lang = "en";
                    string dir = Path.Combine(Runner.tempDir, "con_edge");
                    Directory.CreateDirectory(dir);
                    using (var form = new MiniExplorerForm(dir, new Settings(), Path.Combine(dir, "s.ini")))
                    {
                        form.CreateControl();
                        form.PerformLayout();

                        var consoleOut = (RichTextBox)form.GetType().GetField("consoleOut", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                        var miAppend = form.GetType().GetMethod("AppendConsole", BindingFlags.Instance | BindingFlags.NonPublic, null,
                            new Type[] { typeof(string), typeof(Color), typeof(int) }, null);
                        var miReset = form.GetType().GetMethod("ResetFrameTracking", BindingFlags.Instance | BindingFlags.NonPublic, null,
                            Type.EmptyTypes, null);
                        var miTryFrame = form.GetType().GetMethod("TryFrameRedraw", BindingFlags.Instance | BindingFlags.NonPublic, null,
                            new Type[] { typeof(string) }, null);

                        // mode 1 after mode 0 must NOT overwrite mode 0 banner.
                        // NOTE (real bug found for #27): in src/miniexplorerform.cs:3086-3096,
                        // lastAppendWasOverwrite is never armed on the first mode == 1 call,
                        // so subsequent mode == 1 lines append instead of overwriting.
                        consoleOut.Clear();
                        miReset.Invoke(form, null);
                        miAppend.Invoke(form, new object[] { "BANNER_KEEP", Color.White, 0 });
                        miAppend.Invoke(form, new object[] { "PROG_10%", Color.White, 1 });
                        miAppend.Invoke(form, new object[] { "PROG_50%", Color.White, 1 });
                        miAppend.Invoke(form, new object[] { "PROG_100%", Color.White, 1 });
                        string m1 = consoleOut.Text;
                        Runner.Check("ConsoleEdge: mode 1 preserves mode 0 banner",
                            m1.IndexOf("BANNER_KEEP", StringComparison.Ordinal) >= 0, m1);
                        Runner.Check("ConsoleEdge: mode 1 keeps latest frame",
                            m1.IndexOf("PROG_100%", StringComparison.Ordinal) >= 0, m1);
                        bool lastOverwrite = (bool)form.GetType().GetField("lastAppendWasOverwrite",
                            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
                        Runner.Check("ConsoleEdge: current mode 1 quirk (lastAppendWasOverwrite stays false)",
                            !lastOverwrite && m1.IndexOf("PROG_10%", StringComparison.Ordinal) >= 0, m1);

                        // x20 dedupe.
                        consoleOut.Clear();
                        miReset.Invoke(form, null);
                        miAppend.Invoke(form, new object[] { "SEP", Color.White, 0 });
                        for (int i = 0; i < 20; i++)
                            miAppend.Invoke(form, new object[] { "tick", Color.White, 2 });
                        string beforeEmpty = consoleOut.Text;
                        Runner.Check("ConsoleEdge: x20 duplicate collapsing",
                            beforeEmpty.IndexOf("tick  \u00D720", StringComparison.Ordinal) >= 0 &&
                            beforeEmpty.IndexOf("\u00D719", StringComparison.Ordinal) < 0,
                            beforeEmpty);

                        // Empty and null inputs currently fall through from `mode == 2 && !IsNullOrEmpty`
                        // to mode 0 (appending two blank lines and resetting frame tracking).
                        miAppend.Invoke(form, new object[] { "", Color.White, 2 });
                        miAppend.Invoke(form, new object[] { null, Color.White, 2 });
                        Runner.CheckEq("ConsoleEdge: empty/null mode 2 currently append blank lines",
                            beforeEmpty + "\n\n", consoleOut.Text);

                        // Multi-frame grow (2 -> 4 rows) with varying line lengths.
                        consoleOut.Clear();
                        miReset.Invoke(form, null);
                        string hdr = "ID      STATUS      DETAIL";
                        miAppend.Invoke(form, new object[] { hdr, Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "1       old_short", Color.White, 2 });

                        miAppend.Invoke(form, new object[] { hdr, Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "1       very_long_updated_row_alpha", Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "2       second_row_beta", Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "3       third_row_gamma", Color.White, 2 });
                        string grew = consoleOut.Text;
                        Runner.Check("ConsoleEdge: frame grow replaces old row and adds new",
                            grew.IndexOf("very_long_updated_row_alpha", StringComparison.Ordinal) >= 0 &&
                            grew.IndexOf("third_row_gamma", StringComparison.Ordinal) >= 0 &&
                            grew.IndexOf("old_short", StringComparison.Ordinal) < 0,
                            grew);

                        // Multi-frame shrink after grow (4 -> 2 rows).
                        // NOTE (real bug found for #27): src/miniexplorerform.cs:3129 moves
                        // frameBlockStartChar when a frame grows, so the next header appends
                        // a new block instead of redrawing the previous frame in place.
                        miAppend.Invoke(form, new object[] { hdr, Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "1       shrunk_row_omega", Color.White, 2 });
                        string shrunk = consoleOut.Text;
                        Runner.Check("ConsoleEdge: frame shrink shows latest row (current append-on-grow quirk)",
                            shrunk.IndexOf("shrunk_row_omega", StringComparison.Ordinal) >= 0 &&
                            shrunk.IndexOf("third_row_gamma", StringComparison.Ordinal) < 0,
                            shrunk);

                        // External buffer mutation desync -> TryFrameRedraw resets safely and returns false.
                        miReset.Invoke(form, null);
                        consoleOut.Clear();
                        miAppend.Invoke(form, new object[] { hdr, Color.White, 2 });
                        miAppend.Invoke(form, new object[] { "r1      val1", Color.White, 2 });
                        consoleOut.Text = "MUTATED_EXTERNALLY\n";
                        bool consumed = (bool)miTryFrame.Invoke(form, new object[] { hdr });
                        Runner.Check("ConsoleEdge: offset desync safely resets", !consumed, "");
                    }
                }
                catch (Exception ex) { caught = ex; }
                finally { Loc.Lang = savedLang; }
            });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            bool joined = t.Join(30000);
            Runner.Check("ConsoleEdge: STA thread finished", joined, "");
            if (caught != null) Runner.Check("ConsoleEdge: unexpected exception", false, caught.ToString());
        }

        // Guard #30: deterministic SearchCore scoring, >800 items cache/run, SearchHistoryStore ranking.
        private static void TestSearchCoreAndHistoryGuards()
        {
            string savedPair = SearchCore.SearchPair;
            FieldInfo fiEntries = typeof(SearchHistoryStore).GetField("entries", BindingFlags.Static | BindingFlags.NonPublic);
            object savedEntries = fiEntries != null ? fiEntries.GetValue(null) : null;
            try
            {
                SearchCore.SearchPair = "ru";
                // Repeated calls across allowLevel 0..3 and varying query lengths must stay deterministic.
                var vExact = SearchCore.Variants("notepad");
                int sExact = SearchCore.Score("notepad", vExact, 0);
                int sPrefix = SearchCore.Score("notepad++", vExact, 0);
                int sSub = SearchCore.Score("my notepad app", vExact, 0);
                Runner.Check("SearchGuard: exact > prefix > substring",
                    sExact > sPrefix && sPrefix > sSub && sSub > 0,
                    "e=" + sExact + " p=" + sPrefix + " s=" + sSub);

                // Long query (>64 chars) and repeated calls must not leak state or throw.
                string longQ = new string('a', 80);
                var vLong = SearchCore.Variants(longQ);
                int sl1 = SearchCore.Score(longQ, vLong, 2);
                int sl2 = SearchCore.Score("zzzz", SearchCore.Variants("z"), 0);
                int sl3 = SearchCore.Score(longQ, vLong, 2);
                Runner.Check("SearchGuard: repeated Score deterministic across long/short",
                    sl1 == sl3 && sl1 > 0 && sl2 > 0,
                    "sl1=" + sl1 + " sl2=" + sl2 + " sl3=" + sl3);

                // Large catalog (>800 items) respects limit and keeps exact match on top.
                var big = new List<SearchItem>(1200);
                for (int i = 0; i < 1200; i++)
                {
                    string n = i == 777 ? "targetapp" : "otheritem_" + i;
                    ulong ma, mb;
                    SearchCore.MakeMask(n, out ma, out mb);
                    big.Add(new SearchItem { Name = n, NameLower = n, FullPath = @"C:\" + n, MaskA = ma, MaskB = mb });
                }
                var hits = SearchCore.Run("targetapp", big, 15);
                Runner.Check("SearchGuard: 1200-item Run finds exact match first",
                    hits.Count > 0 && hits.Count <= 15 && hits[0].Name == "targetapp",
                    "count=" + hits.Count);

                // SearchHistoryStore in-memory ranking (no disk writes).
                if (fiEntries != null)
                {
                    var list = new List<SearchHistoryEntry>();
                    list.Add(new SearchHistoryEntry
                    {
                        Query = "code", Name = "OldRare", Path = @"C:\old.exe",
                        Count = 1, LastUsed = DateTime.Now.AddDays(-60).ToString("yyyy-MM-dd HH:mm:ss")
                    });
                    list.Add(new SearchHistoryEntry
                    {
                        Query = "code", Name = "RecentFreq", Path = @"C:\new.exe",
                        Count = 8, LastUsed = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    });
                    list.Add(new SearchHistoryEntry
                    {
                        Query = "bad", Name = "BadDate", Path = @"C:\bad.exe",
                        Count = 2, LastUsed = "not-a-date"
                    });
                    fiEntries.SetValue(null, list);

                    var top = SearchHistoryStore.Top(3);
                    Runner.Check("HistoryGuard: Top ranks recent+frequent first",
                        top.Count == 3 && top[0].Name == "RecentFreq",
                        "first=" + (top.Count > 0 ? top[0].Name : "none"));
                    Runner.Check("HistoryGuard: Boost caps at 5 and ignores case",
                        SearchHistoryStore.Boost("CODE", @"c:\new.exe") == 5,
                        "boost=" + SearchHistoryStore.Boost("CODE", @"c:\new.exe"));
                    Runner.Check("HistoryGuard: Boost missing returns 0",
                        SearchHistoryStore.Boost("nope", @"c:\x.exe") == 0, "");
                }
            }
            finally
            {
                SearchCore.SearchPair = savedPair;
                if (fiEntries != null) fiEntries.SetValue(null, savedEntries);
            }
        }

        // Guard #36: large tiles (Size 2/3/4) non-overlapping + EnsureTabFits idempotence.
        private static void TestGridLargeTilesAndIdempotence()
        {
            MainForm mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            Settings st = new Settings { GridColumns = 6, GridRows = 6, GridExtraRows = 0 };
            typeof(MainForm).GetField("settings", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(mf, st);
            MethodInfo miPlace = typeof(MainForm).GetMethod("PlaceInGrid",
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new Type[] { typeof(List<ShortcutItem>), typeof(ShortcutItem), typeof(int), typeof(int), typeof(int), typeof(int) },
                null);

            var placed = new List<ShortcutItem>();
            int[] sizes = new int[] { 4, 2, 2, 3, 2, 1 };
            foreach (int sz in sizes)
            {
                var it = new ShortcutItem { Name = "S" + sz, Size = sz, GridX = -1, GridY = -1 };
                miPlace.Invoke(mf, new object[] { placed, it, 0, 0, 6, 6 });
                placed.Add(it);
            }

            int overlaps = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                var a = placed[i];
                Rectangle ra = new Rectangle(a.GridX, a.GridY, a.Size, a.Size);
                for (int j = i + 1; j < placed.Count; j++)
                {
                    var b = placed[j];
                    Rectangle rb = new Rectangle(b.GridX, b.GridY, b.Size, b.Size);
                    if (ra.IntersectsWith(rb)) overlaps++;
                }
            }
            Runner.Check("GridGuard: large tiles (4,3,2,1) placed with zero overlaps",
                overlaps == 0, "overlaps=" + overlaps);

            // EnsureTabFits idempotence.
            var tab = new TabData { Name = "Idemp", IsGridLayout = true };
            for (int i = 0; i < 10; i++)
                tab.Items.Add(new ShortcutItem { Name = "I" + i, Size = 2, GridX = (i * 2) % 6, GridY = (i / 3) * 2 });
            bool first = mf.EnsureTabFits(tab);
            int itemsAfter1 = tab.Items.Count;
            bool second = mf.EnsureTabFits(tab);
            Runner.Check("GridGuard: EnsureTabFits packs overflow on first call", first, "");
            Runner.Check("GridGuard: EnsureTabFits idempotent on second call",
                !second && tab.Items.Count == itemsAfter1,
                "second=" + second + " before=" + itemsAfter1 + " after=" + tab.Items.Count);
        }

        // Guard #18: wildcard mask priority (longest mask wins over shorter mask & extension).
        private static void TestFileTypesWildcardPriority()
        {
            var saved = FileTypes.CloneRules();
            try
            {
                var rules = new List<FileTypeRule>();
                rules.Add(new FileTypeRule { Extension = ".txt", IconPath = "ext_txt" });
                rules.Add(new FileTypeRule { Extension = "*.*", IconPath = "mask_any" });
                rules.Add(new FileTypeRule { Extension = "*.gz", IconPath = "mask_gz" });
                rules.Add(new FileTypeRule { Extension = "*.tar.gz", IconPath = "mask_targz" });
                rules.Add(new FileTypeRule { Extension = "report_*.tar.gz", IconPath = "mask_report" });
                FileTypes.ReplaceAll(rules);

                Runner.CheckEq("FileTypesGuard: most specific mask wins",
                    "mask_report", FileTypes.GetIconForPath(@"C:\d\report_2026.tar.gz"));
                Runner.CheckEq("FileTypesGuard: *.tar.gz beats *.*",
                    "mask_targz", FileTypes.GetIconForPath(@"C:\d\backup.tar.gz"));
                // Current contract (for #18): ReplaceAll normalizes "*.gz" -> ".gz"
                // (plain extension), while "*.*" stays a wildcard and therefore beats ".gz".
                Runner.CheckEq("FileTypesGuard: normalized *.gz loses to wildcard *.*",
                    "mask_any", FileTypes.GetIconForPath(@"C:\d\archive.gz"));
                Runner.CheckEq("FileTypesGuard: wildcard *.* beats plain extension",
                    "mask_any", FileTypes.GetIconForPath(@"C:\d\notes.txt"));
                Runner.CheckEq("FileTypesGuard: unmatched extensionless file returns null",
                    null, FileTypes.GetIconForPath(@"C:\d\README"));
            }
            finally
            {
                FileTypes.ReplaceAll(saved);
            }
        }

        // Regression test: live grid metrics + drag cancel on focus loss / capture loss.
        private static void TestGridMetricsAndDragCancel()
        {
            int cw, ch;
            MainForm.ComputeGridMetrics(new Size(900, 952), 17, 16, out cw, out ch);
            Runner.Check("GridMetrics: 900x952 -> cw=52, ch=59", cw == 52 && ch == 59, cw + "x" + ch);
            MainForm.ComputeGridMetrics(new Size(160, 28), 17, 16, out cw, out ch);
            Runner.Check("GridMetrics: tiny 160x28 -> cw=9, ch=1", cw == 9 && ch == 1, cw + "x" + ch);
            MainForm.ComputeGridMetrics(new Size(0, 0), 0, 0, out cw, out ch);
            Runner.Check("GridMetrics: zero size clamps to >=1", cw == 1 && ch == 1, cw + "x" + ch);

            // Simulate an interrupted tile group drag and verify CancelActiveDrag resets state & resumes layout.
            var mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance;
            using (var panel = new Panel { Size = new Size(400, 400) })
            using (var tile = new TileControl { Size = new Size(60, 60), Location = new Point(50, 50), Item = new ShortcutItem { Name = "T", GridX = 1, GridY = 1, Size = 2 } })
            {
                panel.Controls.Add(tile);
                panel.SuspendLayout();
                typeof(MainForm).GetField("isDragging", bf).SetValue(mf, true);
                typeof(MainForm).GetField("dragFiredState", bf).SetValue(mf, true);
                typeof(MainForm).GetField("groupDrag", bf).SetValue(mf, true);
                typeof(MainForm).GetField("draggingTile", bf).SetValue(mf, tile);
                typeof(MainForm).GetField("dragPanel", bf).SetValue(mf, panel);
                typeof(MainForm).GetField("dragSuspendedPanel", bf).SetValue(mf, panel);
                typeof(MainForm).GetField("dragTabData", bf).SetValue(mf, new TabData { IsGridLayout = false });
                typeof(MainForm).GetField("dragTileStartPos", bf).SetValue(mf, new Point(10, 10));

                typeof(MainForm).GetMethod("CancelActiveDrag", bf).Invoke(mf, null);

                Runner.Check("DragCancel: isDragging cleared", !(bool)typeof(MainForm).GetField("isDragging", bf).GetValue(mf), "");
                Runner.Check("DragCancel: groupDrag cleared", !(bool)typeof(MainForm).GetField("groupDrag", bf).GetValue(mf), "");
                Runner.Check("DragCancel: draggingTile cleared", typeof(MainForm).GetField("draggingTile", bf).GetValue(mf) == null, "");
                Runner.Check("DragCancel: dragSuspendedPanel cleared", typeof(MainForm).GetField("dragSuspendedPanel", bf).GetValue(mf) == null, "");
                Runner.Check("DragCancel: free tile snapped back", tile.Location == new Point(10, 10), tile.Location.ToString());
            }

            // Verify GroupSurface.CancelActiveDrag clears ActiveDragSurface cleanly.
            var gs = new GroupSurface { Group = new TileGroup { X = 1, Y = 1, W = 4, H = 4 } };
            using (var gp = new Panel { Size = new Size(300, 300) })
            {
                gs.OwnerPanel = gp;
                gp.SuspendLayout();
                typeof(GroupSurface).GetField("dragging", bf).SetValue(gs, true);
                GroupSurface.ActiveDragSurface = gs;
                GroupSurface.CancelActiveDrag();
                Runner.Check("GroupDragCancel: ActiveDragSurface cleared", GroupSurface.ActiveDragSurface == null, "");
                Runner.Check("GroupDragCancel: dragging flag cleared", !(bool)typeof(GroupSurface).GetField("dragging", bf).GetValue(gs), "");
            }
        }

        // Regression test: blank all-transparent icon guard & crisp 256 px preservation.
        private static void TestIconTransparencyAndDownscale()
        {
            using (var blank = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                Runner.Check("IconGuard: blank bitmap has no visible pixels", !IconExtractor.HasVisiblePixels(blank), "");
                bool allTrans;
                Bitmap res = IconExtractor.TrimTransparent(blank, out allTrans);
                Runner.Check("IconGuard: TrimTransparent flags allTransparent", allTrans && ReferenceEquals(res, blank), "");
            }

            // Sparse 1px-thin faint icon must NOT be treated as blank / deleted by DiskCacheGet.
            using (var sparse = new Bitmap(256, 256, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                sparse.SetPixel(13, 17, Color.FromArgb(1, 255, 255, 255));
                Runner.Check("IconGuard: sparse 1px alpha=1 pixel is preserved as visible",
                    IconExtractor.HasVisiblePixels(sparse), "");
            }

            using (var visible = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(visible))
                using (var b = new SolidBrush(Color.Red))
                    g.FillRectangle(b, 10, 12, 20, 22);
                Runner.Check("IconGuard: red bitmap has visible pixels", IconExtractor.HasVisiblePixels(visible), "");
                bool allTrans;
                using (var trimmed = IconExtractor.TrimTransparent(visible, out allTrans))
                {
                    Runner.Check("IconGuard: trimmed not allTransparent", !allTrans, "");
                    Runner.Check("IconGuard: trimmed cropped tightly", trimmed.Width == 20 && trimmed.Height == 22,
                        trimmed.Width + "x" + trimmed.Height);
                }
            }

            using (var crisp256 = new Bitmap(256, 256, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var kept = IconExtractor.DownscaleIfHuge(crisp256, 512);
                Runner.Check("IconGuard: 256x256 kept verbatim (crisp 4x4/6x6)",
                    ReferenceEquals(kept, crisp256) && kept.Width == 256 && kept.Height == 256,
                    kept.Width + "x" + kept.Height);
            }

            var huge = new Bitmap(1600, 800, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var scaled = IconExtractor.DownscaleIfHuge(huge, 512))
            {
                Runner.Check("IconGuard: 1600x800 capped to 512x256",
                    scaled.Width == 512 && scaled.Height == 256,
                    scaled.Width + "x" + scaled.Height);
            }
        }

        // Regression test: SearchResultsList font reuse, validation, and recovery from disposed Font on HandleCreated.
        private static void TestSearchListFontSafety()
        {
            var mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance;
            Type listType = typeof(MainForm).GetNestedType("SearchResultsList", BindingFlags.NonPublic);
            var list = (ListBox)Activator.CreateInstance(listType);
            try
            {
                typeof(MainForm).GetField("panelSearchList", bf).SetValue(mf, list);
                typeof(MainForm).GetField("settings", bf).SetValue(mf, new Settings { SearchResultsFontSize = 11 });
                typeof(MainForm).GetField("panelSearchPrepared", bf).SetValue(mf,
                    Activator.CreateInstance(typeof(MainForm).GetField("panelSearchPrepared", bf).FieldType));
                typeof(MainForm).GetField("panelSearchPastPrepared", bf).SetValue(mf,
                    Activator.CreateInstance(typeof(MainForm).GetField("panelSearchPastPrepared", bf).FieldType));

                MethodInfo apply = typeof(MainForm).GetMethod("ApplySearchListFont", bf);
                apply.Invoke(mf, null);
                Font f1 = (Font)typeof(MainForm).GetField("searchListFont", bf).GetValue(mf);
                Runner.Check("SearchFont: initial font created and assigned", f1 != null && ReferenceEquals(list.Font, f1), "");

                // Same family/size must reuse the existing font (no GDI HFONT churn).
                apply.Invoke(mf, null);
                Font f2 = (Font)typeof(MainForm).GetField("searchListFont", bf).GetValue(mf);
                Runner.Check("SearchFont: unchanged settings reuses font instance", ReferenceEquals(f1, f2), "");

                // Changing size creates a valid new font and disposes the old one safely.
                ((Settings)typeof(MainForm).GetField("settings", bf).GetValue(mf)).SearchResultsFontSize = 13;
                apply.Invoke(mf, null);
                Font f3 = (Font)typeof(MainForm).GetField("searchListFont", bf).GetValue(mf);
                Runner.Check("SearchFont: changed size creates valid new font", f3 != null && !ReferenceEquals(f1, f3) && f3.Height > 0, "");

                // Simulate a disposed font before handle creation: OnHandleCreated must recover cleanly.
                f3.Dispose();
                IntPtr h = list.Handle;
                Runner.Check("SearchFont: OnHandleCreated recovers from disposed font", h != IntPtr.Zero && list.Font.Height > 0, "");
            }
            finally
            {
                Font cur = (Font)typeof(MainForm).GetField("searchListFont", bf).GetValue(mf);
                list.Dispose();
                if (cur != null) { try { cur.Dispose(); } catch { } }
            }
        }

        // Regression test: MarkGridOccExact must not clamp overflowing cells upward into bottom rows.
        private static void TestMarkGridOccExact()
        {
            MethodInfo m = typeof(MainForm).GetMethod("MarkGridOccExact", BindingFlags.NonPublic | BindingFlags.Static);
            var occ = new bool[6, 6];
            m.Invoke(null, new object[] { occ, 1, 6, 2, 6, 6 }); // completely below visible grid
            bool any = false;
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                    if (occ[y, x]) any = true;
            Runner.Check("MarkGridOccExact: overflow below grid marks nothing in visible rows", !any, "");

            m.Invoke(null, new object[] { occ, 2, 5, 2, 6, 6 }); // straddles bottom edge
            Runner.Check("MarkGridOccExact: straddle marks only row 5, never clamped to row 4",
                !occ[4, 2] && !occ[4, 3] && occ[5, 2] && occ[5, 3] && !occ[5, 1] && !occ[5, 4], "");
        }

        // Regression test: ActivateStartupTab must clear active search even when ShowTabName is empty ("last tab").
        private static void TestActivateStartupTabClearsSearch()
        {
            var mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Instance;
            using (var overlay = new Panel { Visible = true })
            using (var box = new TextBox { Text = "calc" })
            {
                var tab = new TabData { Name = "Games" };
                typeof(MainForm).GetField("settings", bf).SetValue(mf, new Settings { ShowTabName = "" });
                typeof(MainForm).GetField("activeTabData", bf).SetValue(mf, tab);
                typeof(MainForm).GetField("panelSearchActive", bf).SetValue(mf, true);
                typeof(MainForm).GetField("panelSearchOverlay", bf).SetValue(mf, overlay);
                typeof(MainForm).GetField("panelSearchBox", bf).SetValue(mf, box);
                typeof(MainForm).GetField("panelSearchPast", bf).SetValue(mf,
                    Activator.CreateInstance(typeof(MainForm).GetField("panelSearchPast", bf).FieldType));
                typeof(MainForm).GetField("panelSearchVariants", bf).SetValue(mf, new List<string> { "calc" });
                typeof(MainForm).GetField("panelSearchPrepared", bf).SetValue(mf,
                    Activator.CreateInstance(typeof(MainForm).GetField("panelSearchPrepared", bf).FieldType));
                typeof(MainForm).GetField("panelSearchPastPrepared", bf).SetValue(mf,
                    Activator.CreateInstance(typeof(MainForm).GetField("panelSearchPastPrepared", bf).FieldType));

                MethodInfo activate = typeof(MainForm).GetMethod("ActivateStartupTab", bf);
                activate.Invoke(mf, null);

                bool stillActive = (bool)typeof(MainForm).GetField("panelSearchActive", bf).GetValue(mf);
                TabData afterTab = (TabData)typeof(MainForm).GetField("activeTabData", bf).GetValue(mf);
                Runner.Check("ActivateStartupTab: clears panelSearchActive when ShowTabName is empty", !stillActive, "");
                Runner.Check("ActivateStartupTab: hides search overlay and clears box", !overlay.Visible && box.Text.Length == 0, "");
                Runner.Check("ActivateStartupTab: keeps active last tab intact", ReferenceEquals(tab, afterTab), "");
            }
        }

        // Regression test: IconExtractor.GetIcon must work concurrently across two STA threads
        // and an MTA thread without InvalidCastException (E_NOINTERFACE) on the singleton IImageList.
        private static void TestIconExtractorConcurrentStaAndMta()
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            FieldInfo errField = typeof(IconExtractor).GetField("imlErrorLogged", BindingFlags.NonPublic | BindingFlags.Static);
            int prevErr = (int)errField.GetValue(null);
            errField.SetValue(null, 0);

            string err1 = null, err2 = null, err3 = null;
            int w1 = 0, w2 = 0, w3 = 0;
            int readyCount = 0;
            using (var go = new ManualResetEvent(false))
            {
                Action waitStart = delegate()
                {
                    if (Interlocked.Increment(ref readyCount) == 3) go.Set();
                    else go.WaitOne(5000);
                };

                var t1 = new Thread((ThreadStart)delegate()
                {
                    waitStart();
                    try
                    {
                        for (int i = 0; i < 5; i++)
                            using (var img = IconExtractor.GetIcon(winDir, true))
                                if (img != null) w1 = img.Width;
                    }
                    catch (Exception ex) { err1 = ex.GetType().Name + ": " + ex.Message; }
                });
                var t2 = new Thread((ThreadStart)delegate()
                {
                    waitStart();
                    try
                    {
                        for (int i = 0; i < 5; i++)
                            using (var img = IconExtractor.GetIcon(winDir, true))
                                if (img != null) w2 = img.Width;
                    }
                    catch (Exception ex) { err2 = ex.GetType().Name + ": " + ex.Message; }
                });
                var t3 = new Thread(delegate()
                {
                    waitStart();
                    try
                    {
                        for (int i = 0; i < 5; i++)
                            using (var img = IconExtractor.GetIcon(winDir, true))
                                if (img != null) w3 = img.Width;
                    }
                    catch (Exception ex) { err3 = ex.GetType().Name + ": " + ex.Message; }
                });
                t1.SetApartmentState(ApartmentState.STA);
                t2.SetApartmentState(ApartmentState.STA);
                t3.SetApartmentState(ApartmentState.MTA);
                t1.Start(); t2.Start(); t3.Start();
                bool joined = t1.Join(10000) && t2.Join(10000) && t3.Join(10000);
                int imlErr = (int)errField.GetValue(null);
                errField.SetValue(null, prevErr);

                Runner.Check("IconExtractor: concurrent STA1/STA2/MTA threads completed", joined, "");
                Runner.Check("IconExtractor: zero IImageList errors during concurrent calls", imlErr == 0, "imlErrorLogged=" + imlErr);
                Runner.Check("IconExtractor: STA1 returned visible icon", err1 == null && w1 > 0, err1 ?? ("w=" + w1));
                Runner.Check("IconExtractor: STA2 concurrent returned visible icon", err2 == null && w2 > 0, err2 ?? ("w=" + w2));
                Runner.Check("IconExtractor: MTA returned visible icon", err3 == null && w3 > 0, err3 ?? ("w=" + w3));
            }
        }

        // Regression test: TrimFolderCompose rejects blank images and tiny dust-speck previews,
        // while keeping valid folder icons/previews; DiskCacheDeleteByKey removes poisoned entries.
        private static void TestTrimFolderComposeRejectsBlankAndSpecks()
        {
            using (var blank = new Bitmap(128, 128, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                Image res = MainForm.TrimFolderCompose(blank);
                Runner.Check("TrimFolderCompose: blank 128x128 rejected", res == null, "");
                if (res != null) res.Dispose();
            }

            // Boundary: 15 solid pixels rejected, 16 solid pixels accepted.
            using (var fifteen = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                for (int i = 0; i < 15; i++) fifteen.SetPixel(10 + i, 10, Color.FromArgb(200, 255, 255, 255));
                Image res = MainForm.TrimFolderCompose(fifteen);
                Runner.Check("TrimFolderCompose: 15-pixel speck rejected", res == null, "");
                if (res != null) res.Dispose();
            }

            // A 16x1 pure-white line is visually invisible on light themes -> MUST be rejected.
            using (var sixteen = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                for (int i = 0; i < 16; i++) sixteen.SetPixel(10 + i, 10, Color.FromArgb(200, 255, 255, 255));
                Image res = MainForm.TrimFolderCompose(sixteen);
                Runner.Check("TrimFolderCompose: 16x1 white line rejected", res == null, "");
                if (res != null) res.Dispose();
            }

            // Solid uniform pure-white 64x64 bitmap (corrupt blank shell HBITMAP) -> MUST be rejected.
            using (var solidWhite = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(solidWhite)) g.Clear(Color.White);
                Image res = MainForm.TrimFolderCompose(solidWhite);
                Runner.Check("TrimFolderCompose: solid white 64x64 rejected", res == null, "");
                if (res != null) res.Dispose();
            }

            // Faint shadow-only 64x64 bitmap (alpha = 32 < 64) -> MUST be rejected.
            using (var faint = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(faint)) g.Clear(Color.FromArgb(32, 80, 80, 80));
                Image res = MainForm.TrimFolderCompose(faint);
                Runner.Check("TrimFolderCompose: faint alpha=32 ghost rejected", res == null, "");
                if (res != null) res.Dispose();
            }

            // Realistic multi-color folder glyph centered inside 64x64 -> MUST be accepted and trimmed.
            var realFolder = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            Image realRes = null;
            try
            {
                using (var g = Graphics.FromImage(realFolder))
                {
                    g.Clear(Color.Transparent);
                    using (var b1 = new SolidBrush(Color.FromArgb(255, 240, 200, 80)))
                        g.FillRectangle(b1, 16, 20, 32, 24);
                    using (var b2 = new SolidBrush(Color.FromArgb(255, 200, 150, 40)))
                        g.FillRectangle(b2, 16, 16, 14, 6);
                }
                realRes = MainForm.TrimFolderCompose(realFolder);
                Runner.Check("TrimFolderCompose: real folder accepted and trimmed",
                    realRes != null && realRes.Width == 32 && realRes.Height == 28,
                    realRes != null ? (realRes.Width + "x" + realRes.Height) : "null");
            }
            finally
            {
                if (realRes != null) realRes.Dispose();
                else realFolder.Dispose();
            }

            var real = new Bitmap(128, 128, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            Image trimmed = null;
            try
            {
                using (var g = Graphics.FromImage(real))
                    g.FillRectangle(Brushes.Gold, 32, 32, 64, 64);
                trimmed = MainForm.TrimFolderCompose(real);
                Runner.Check("TrimFolderCompose: real 64x64 glyph preserved and trimmed",
                    trimmed != null && trimmed.Width == 64 && trimmed.Height == 64,
                    trimmed != null ? (trimmed.Width + "x" + trimmed.Height) : "null");
            }
            finally
            {
                if (trimmed != null) trimmed.Dispose();
                else real.Dispose();
            }

            // DiskCacheDeleteByKey round-trip (uses a unique test key cleaned up in finally).
            string key = "test_delete_key_" + Guid.NewGuid().ToString("N");
            try
            {
                using (var tmp = new Bitmap(8, 8, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(tmp)) g.Clear(Color.Red);
                    IconExtractor.DiskCachePutByKey(key, tmp);
                }
                using (var loaded = IconExtractor.DiskCacheGetByKey(key))
                    Runner.Check("DiskCacheDeleteByKey: test entry written", loaded != null, "");
                IconExtractor.DiskCacheDeleteByKey(key);
                using (var after = IconExtractor.DiskCacheGetByKey(key))
                    Runner.Check("DiskCacheDeleteByKey: test entry removed", after == null, "");
            }
            finally { IconExtractor.DiskCacheDeleteByKey(key); }
        }

        // Regression test: UwpApps must treat E_NOINTERFACE / REGDB_E_CLASSNOTREG / InvalidCastException
        // as permanent unavailability while leaving transient errors (e.g. E_ACCESSDENIED) retryable.
        private static void TestUwpAppsAamErrorClassification()
        {
            Runner.Check("UwpApps: InvalidCastException is permanent",
                UwpApps.IsPermanentActivationManagerError(new InvalidCastException("cast failed")), "");
            Runner.Check("UwpApps: E_NOINTERFACE (0x80004002) is permanent",
                UwpApps.IsPermanentActivationManagerError(new System.Runtime.InteropServices.COMException("no iface", unchecked((int)0x80004002))), "");
            Runner.Check("UwpApps: REGDB_E_CLASSNOTREG (0x80040154) is permanent",
                UwpApps.IsPermanentActivationManagerError(new System.Runtime.InteropServices.COMException("not reg", unchecked((int)0x80040154))), "");
            Runner.Check("UwpApps: E_ACCESSDENIED (0x80070005) is NOT permanent",
                !UwpApps.IsPermanentActivationManagerError(new System.Runtime.InteropServices.COMException("denied", unchecked((int)0x80070005))), "");
            Runner.Check("UwpApps: null is NOT permanent",
                !UwpApps.IsPermanentActivationManagerError(null), "");
        }

        // Regression test: IconFailRetryMinutes must match the requested { 1, 15 } schedule.
        private static void TestIconFailRetryMinutes()
        {
            var mins = MainForm.IconFailRetryMinutes;
            Runner.Check("IconFailRetryMinutes: length == 2 and values == { 1, 15 }",
                mins != null && mins.Length == 2 && mins[0] == 1 && mins[1] == 15,
                mins == null ? "null" : string.Join(",", mins));
        }

        // Tests byte-budget LRU eviction and shared ref-count lifetime (no clone for UI callers).
        private static void TestIconCacheByteBudgetAndRefCount()
        {
            var put = typeof(IconExtractor).GetMethod("CachePut", BindingFlags.NonPublic | BindingFlags.Static,
                null, new Type[] { typeof(string), typeof(Image), typeof(bool) }, null);
            var acq = typeof(IconExtractor).GetMethod("CacheAcquire", BindingFlags.NonPublic | BindingFlags.Static);
            Runner.Check("IconCache: CachePut/CacheAcquire found", put != null && acq != null, "");

            // Use unique keys so we do not disturb unrelated test entries; clean up in finally.
            string prefix = "memtest_" + Guid.NewGuid().ToString("N") + "_";
            var held = new List<Image>();
            try
            {
                // Add 14 x 512x512 ARGB bitmaps (1 MB each = 14 MB > 12 MB budget).
                for (int i = 0; i < 14; i++)
                {
                    var bmp = new Bitmap(512, 512, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    Image ref0 = (Image)put.Invoke(null, new object[] { prefix + i, bmp, i == 0 });
                    if (i == 0 && ref0 != null) held.Add(ref0);
                }
                Runner.Check("IconCache: byte budget enforced <= 12 MB",
                    IconExtractor.IconCacheBytes <= IconExtractor.IconCacheMaxBytes,
                    IconExtractor.IconCacheBytes.ToString());

                // First entry (0) must be evicted from the cache, yet remain alive because we hold a ref.
                var recheck0 = (Image)acq.Invoke(null, new object[] { prefix + 0 });
                Runner.Check("IconCache: oldest entry evicted past byte budget", recheck0 == null, "");
                Runner.Check("IconCache: held shared image survives eviction",
                    held.Count == 1 && held[0].Width == 512 && held[0].Height == 512, "");

                // Acquire last entry twice and verify identical reference (zero clone).
                var a1 = (Image)acq.Invoke(null, new object[] { prefix + 13 });
                var a2 = (Image)acq.Invoke(null, new object[] { prefix + 13 });
                try
                {
                    Runner.Check("IconCache: Acquire returns same reference (zero clone)",
                        a1 != null && ReferenceEquals(a1, a2), "");
                }
                finally
                {
                    IconExtractor.ReleaseImage(a1);
                    IconExtractor.ReleaseImage(a2);
                }

                // Release held ref on evicted entry 0: it should now be disposed.
                var evicted = held[0];
                held.Clear();
                IconExtractor.ReleaseImage(evicted);
                bool disposed = false;
                try { int _ = evicted.Width; } catch (ArgumentException) { disposed = true; }
                Runner.Check("IconCache: evicted image disposed on final ReleaseImage", disposed, "");
            }
            finally
            {
                for (int i = 0; i < held.Count; i++) IconExtractor.ReleaseImage(held[i]);
                IconExtractor.ClearSessionCacheOnly();
            }
        }

        // Tests hex-table CacheFileForKey and reusable [ThreadStatic] buffers across varying sizes.
        private static void TestCacheFileForKeyAndBuffers()
        {
            string f1 = IconExtractor.CacheFileForKey("L|c:\\apps\\demo.exe");
            string f2 = IconExtractor.CacheFileForKey("L|c:\\apps\\demo.exe");
            string name = f1 == null ? "" : Path.GetFileName(f1);
            Runner.Check("CacheFileForKey: deterministic 32-hex .png name",
                !string.IsNullOrEmpty(f1) && f1 == f2 && name.Length == 36 && name.EndsWith(".png", StringComparison.Ordinal),
                name);
            bool allHex = true;
            for (int i = 0; i < 32 && i < name.Length; i++)
            {
                char c = name[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) { allHex = false; break; }
            }
            Runner.Check("CacheFileForKey: lowercase hex only", allHex, name);

            // Exercise HasVisiblePixels and TrimTransparent on small -> large -> small sizes.
            int[] dims = { 16, 256, 64, 300 };
            for (int i = 0; i < dims.Length; i++)
            {
                int d = dims[i];
                Bitmap b = new Bitmap(d, d, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                Bitmap trimmed = null;
                try
                {
                    b.SetPixel(d / 2, d / 2, Color.FromArgb(255, 10, 20, 30));
                    Runner.Check("Buffers: HasVisiblePixels true for " + d + "x" + d, IconExtractor.HasVisiblePixels(b), "");
                    bool allTrans;
                    int solid;
                    trimmed = IconExtractor.TrimTransparent(b, out allTrans, out solid, 1);
                    if (!ReferenceEquals(trimmed, b)) b = null; // TrimTransparent disposed original
                    Runner.Check("Buffers: TrimTransparent 1x1 crop for " + d + "x" + d,
                        !allTrans && solid == 1 && trimmed.Width == 1 && trimmed.Height == 1,
                        trimmed.Width + "x" + trimmed.Height + " solid=" + solid);
                }
                finally
                {
                    if (trimmed != null) trimmed.Dispose();
                    if (b != null) b.Dispose();
                }
            }
        }

        // Tests ZipWriter skips Deflate for already-compressed formats and round-trips via ZipReader.
        private static void TestZipWriterSkipsDeflateForMedia()
        {
            Runner.Check("ZipWriter: .png/.jpg/.zip skipped",
                ZipWriter.ShouldSkipDeflate("ico/a.PNG") &&
                ZipWriter.ShouldSkipDeflate("photo.jpg") &&
                ZipWriter.ShouldSkipDeflate("old.zip"), "");
            Runner.Check("ZipWriter: .xml/.ini/.txt deflated",
                !ZipWriter.ShouldSkipDeflate("records.xml") &&
                !ZipWriter.ShouldSkipDeflate("settings.ini") &&
                !ZipWriter.ShouldSkipDeflate("notes.txt"), "");

            string dir = Path.Combine(Path.GetTempPath(), "tilettes_zipskip_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string png = Path.Combine(dir, "sample.png");
                string txt = Path.Combine(dir, "sample.txt");
                string zip = Path.Combine(dir, "out.zip");
                var pngData = new byte[256];
                for (int i = 0; i < pngData.Length; i++) pngData[i] = (byte)(i & 0xFF);
                File.WriteAllBytes(png, pngData);
                File.WriteAllText(txt, new string('A', 512), Encoding.UTF8);

                var items = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("ico/sample.png", png),
                    new KeyValuePair<string, string>("sample.txt", txt)
                };
                Runner.Check("ZipWriter: Create succeeded", ZipWriter.Create(zip, items), "");

                // Inspect local file header compression methods (offset + 8, uint16).
                byte[] raw = File.ReadAllBytes(zip);
                ushort method1 = BitConverter.ToUInt16(raw, 8);
                uint comp1 = BitConverter.ToUInt32(raw, 18);
                ushort nameLen1 = BitConverter.ToUInt16(raw, 26);
                ushort extraLen1 = BitConverter.ToUInt16(raw, 28);
                int off2 = 30 + nameLen1 + extraLen1 + (int)comp1;
                ushort method2 = BitConverter.ToUInt16(raw, off2 + 8);
                Runner.Check("ZipWriter: png stored (method=0)", method1 == 0, "method=" + method1);
                Runner.Check("ZipWriter: txt deflated (method=8)", method2 == 8, "method=" + method2);

                using (var zr = ZipReader.Open(zip))
                {
                    ZipReader.Entry pngEntry = null;
                    foreach (var en in zr.Entries)
                    {
                        if (en.Name == "ico/sample.png") { pngEntry = en; break; }
                    }
                    string outPng = Path.Combine(dir, "back.png");
                    if (pngEntry != null) zr.Extract(pngEntry, outPng);
                    byte[] backPng = File.Exists(outPng) ? File.ReadAllBytes(outPng) : null;
                    Runner.Check("ZipWriter: png round-trip exact", backPng != null && backPng.Length == pngData.Length, "");
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        // Tests HashSet IsMediaFile and IsVirtualTilePath (used to skip virtual tiles in RebuildAllIcons).
        private static void TestIsMediaFileAndVirtualPaths()
        {
            Runner.Check("IsMediaFile: case-insensitive hits",
                MainForm.IsMediaFile(@"C:\p\photo.JPG") &&
                MainForm.IsMediaFile(@"C:\p\clip.mp4") &&
                MainForm.IsMediaFile(@"C:\p\pic.WebP"), "");
            Runner.Check("IsMediaFile: non-media and shell rejected",
                !MainForm.IsMediaFile(@"C:\p\app.exe") &&
                !MainForm.IsMediaFile(@"shell:AppsFolder\foo.png") &&
                !MainForm.IsMediaFile(""), "");

            Runner.Check("IsVirtualTilePath: virtual prefixes recognized",
                MainForm.IsVirtualTilePath("startmenu:") &&
                MainForm.IsVirtualTilePath("power:shutdown") &&
                MainForm.IsVirtualTilePath("power:restart") &&
                MainForm.IsVirtualTilePath("shell:AppsFolder\\Test"), "");
            Runner.Check("IsVirtualTilePath: real paths NOT virtual",
                !MainForm.IsVirtualTilePath(@"C:\Windows\notepad.exe") &&
                !MainForm.IsVirtualTilePath(@"D:\GssX"), "");
        }

        // Tests partial FIFO eviction (instead of full Clear) on UiText caches.
        private static void TestTextCachePartialEviction()
        {
            BindingFlags bf = BindingFlags.NonPublic | BindingFlags.Static;
            var dictField = typeof(UiText).GetField("TileLabelCache", bf);
            var orderField = typeof(UiText).GetField("TileLabelOrder", bf);
            var dict = (Dictionary<string, string>)dictField.GetValue(null);
            var order = (Queue<string>)orderField.GetValue(null);
            lock (dict) { dict.Clear(); order.Clear(); }
            try
            {
                for (int i = 0; i < 1025; i++)
                    UiText.TileLabel("Item" + i, @"C:\x\Item" + i + ".exe", false, false);
                int countAfter;
                bool hasOld, hasNew;
                lock (dict)
                {
                    countAfter = dict.Count;
                    hasOld = dict.ContainsKey("Item0\u0001C:\\x\\Item0.exe\u0001--");
                    hasNew = dict.ContainsKey("Item1024\u0001C:\\x\\Item1024.exe\u0001--");
                }
                Runner.Check("TextCache: partial eviction keeps ~half", countAfter > 400 && countAfter < 700, "count=" + countAfter);
                Runner.Check("TextCache: oldest evicted, newest retained", !hasOld && hasNew, "");
            }
            finally
            {
                lock (dict) { dict.Clear(); order.Clear(); }
            }
        }

        // Regression test: TileControl.FindContainingGroup reflects in-place group move/resize/overlap
        // when GroupLayoutVersion bumps, and DisposeControlTree disposes every child control.
        private static void TestGroupCacheVersionAndDisposeTree()
        {
            var g1 = new TileGroup { Name = "G1", X = 0, Y = 1, W = 2, H = 2 };
            var g2 = new TileGroup { Name = "G2", X = 10, Y = 10, W = 2, H = 2 };
            var tab = new TabData { Name = "T", IsGridLayout = true };
            tab.EnsureGroups().Add(g1);
            tab.EnsureGroups().Add(g2);
            var item = new ShortcutItem { Name = "A", GridX = 5, GridY = 5 };
            MethodInfo find = typeof(TileControl).GetMethod("FindContainingGroup", BindingFlags.NonPublic | BindingFlags.Instance);
            using (var tc = new TileControl { TabData = tab, Item = item })
            {
                Runner.Check("GroupCache: initially null", find.Invoke(tc, null) == null, "");
                // Move g1 onto item in-place and bump version.
                g1.X = 4; g1.Y = 4; g1.W = 3; g1.H = 3;
                Interlocked.Increment(ref MainForm.GroupLayoutVersion);
                Runner.Check("GroupCache: picks up moved g1", ReferenceEquals(find.Invoke(tc, null), g1), "");
                // Move higher-z-order g2 over g1 and bump version.
                g2.X = 4; g2.Y = 4; g2.W = 3; g2.H = 3;
                Interlocked.Increment(ref MainForm.GroupLayoutVersion);
                Runner.Check("GroupCache: picks up overlapping higher-z g2", ReferenceEquals(find.Invoke(tc, null), g2), "");
            }

            // DisposeControlTree must dispose every tile without skipping during backward iteration.
            var mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            MethodInfo disposeTree = typeof(MainForm).GetMethod("DisposeControlTree", BindingFlags.NonPublic | BindingFlags.Instance);
            using (var panel = new Panel())
            {
                var tiles = new List<TileControl>();
                for (int i = 0; i < 6; i++)
                {
                    var t = new TileControl();
                    tiles.Add(t);
                    panel.Controls.Add(t);
                }
                disposeTree.Invoke(mf, new object[] { panel });
                bool allDisposed = true;
                for (int i = 0; i < tiles.Count; i++)
                    if (!tiles[i].IsDisposed) allDisposed = false;
                Runner.Check("DisposeControlTree: all 6 tiles disposed, none skipped",
                    allDisposed && panel.Controls.Count == 0, "left=" + panel.Controls.Count);
            }
        }

        // Regression test: DrawFitShared and CloneSharedSafe on the same shared bitmap must not throw.
        private static void TestSharedDrawAndCloneConcurrency()
        {
            var bmp = new Bitmap(128, 128, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            IconExtractor.RegisterSharedImage(bmp);
            Exception err = null;
            try
            {
                var t1 = new Thread((ThreadStart)delegate
                {
                    try
                    {
                        using (var canvas = new Bitmap(64, 64))
                        using (var g = Graphics.FromImage(canvas))
                        {
                            for (int i = 0; i < 40; i++)
                                IconExtractor.DrawFitShared(g, bmp, new Rectangle(0, 0, 64, 64), false);
                        }
                    }
                    catch (Exception ex) { err = ex; }
                });
                var t2 = new Thread((ThreadStart)delegate
                {
                    try
                    {
                        for (int i = 0; i < 40; i++)
                        {
                            using (var c = IconExtractor.CloneSharedSafe(bmp))
                            {
                                if (c == null || c.Width != 128) throw new Exception("clone failed");
                            }
                        }
                    }
                    catch (Exception ex) { err = ex; }
                });
                t1.Start();
                t2.Start();
                t1.Join();
                t2.Join();
                Runner.Check("SharedGDI: concurrent DrawFitShared + CloneSharedSafe error-free",
                    err == null, err == null ? "" : err.ToString());
            }
            finally
            {
                IconExtractor.ReleaseImage(bmp);
            }
        }

        // Regression test: DrawFit must keep HighQualityBicubic at rest (even on small <=48px targets)
        // and only drop to Bilinear when fastScale is explicitly requested (during drag).
        private static void TestDrawFitSharpAtRest()
        {
            using (var src = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var canvas = new Bitmap(48, 48, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(canvas))
            {
                IconExtractor.DrawFit(g, src, new Rectangle(0, 0, 32, 32), false);
                Runner.Check("DrawFit: HighQualityBicubic at rest for 32x32 target",
                    g.InterpolationMode == System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic &&
                    g.PixelOffsetMode == System.Drawing.Drawing2D.PixelOffsetMode.HighQuality,
                    g.InterpolationMode.ToString());

                IconExtractor.DrawFit(g, src, new Rectangle(0, 0, 32, 32), true);
                Runner.Check("DrawFit: Bilinear only when fastScale=true",
                    g.InterpolationMode == System.Drawing.Drawing2D.InterpolationMode.Bilinear,
                    g.InterpolationMode.ToString());
            }
        }

        private static byte[] BuildSyntheticLnkWithArgs(string targetPath, string workDir, string args, bool unicode, bool includeIdList)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                byte[] header = new byte[0x4C];
                header[0] = 0x4C;
                int flags = 0x02; // HasLinkInfo
                if (includeIdList) flags |= 0x01;
                if (workDir != null) flags |= 0x10;
                if (args != null) flags |= 0x20;
                if (unicode) flags |= 0x80;
                header[0x14] = (byte)(flags & 0xFF);
                header[0x15] = (byte)((flags >> 8) & 0xFF);
                header[0x16] = (byte)((flags >> 16) & 0xFF);
                header[0x17] = (byte)((flags >> 24) & 0xFF);
                bw.Write(header);

                if (includeIdList)
                {
                    // Fake 6-byte IDList (4 payload bytes + 2-byte terminal zero)
                    bw.Write((ushort)6);
                    bw.Write(new byte[] { 0x14, 0x00, 0x1F, 0x50, 0x00, 0x00 });
                }

                // LinkInfo (ANSI LocalBasePath)
                byte[] pathBytes = Encoding.Default.GetBytes((targetPath ?? "") + "\0");
                int linkInfoHeaderSize = 0x1C;
                int localBaseOff = linkInfoHeaderSize;
                int commonOff = localBaseOff + pathBytes.Length;
                byte[] commonBytes = new byte[] { 0 };
                int linkInfoSize = commonOff + commonBytes.Length;
                bw.Write(linkInfoSize);
                bw.Write(linkInfoHeaderSize);
                bw.Write(1); // VolumeIDAndLocalBasePath
                bw.Write(0); // VolumeIDOffset
                bw.Write(localBaseOff);
                bw.Write(0); // CommonNetworkRelativeLinkOffset
                bw.Write(commonOff);
                bw.Write(pathBytes);
                bw.Write(commonBytes);

                Action<string> writeStr = delegate(string s)
                {
                    string v = s ?? "";
                    bw.Write((ushort)v.Length);
                    if (unicode) bw.Write(Encoding.Unicode.GetBytes(v));
                    else bw.Write(Encoding.Default.GetBytes(v));
                };
                if (workDir != null) writeStr(workDir);
                if (args != null) writeStr(args);
                return ms.ToArray();
            }
        }

        private static void TestOpenContainingFolderModeSettingsAndResolve()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "tilettes_ocfm_" + Guid.NewGuid().ToString("N"));
            string icoDir = Path.Combine(tmp, "ico");
            string deskDir = Path.Combine(tmp, "desk");
            string appDir = Path.Combine(tmp, "app");
            Directory.CreateDirectory(icoDir);
            Directory.CreateDirectory(deskDir);
            Directory.CreateDirectory(appDir);
            try
            {
                string realExe = Path.Combine(appDir, "game.exe");
                File.WriteAllText(realExe, "bin");
                string deskLnk = Path.Combine(deskDir, "game.lnk");
                File.WriteAllBytes(deskLnk, BuildSyntheticLnkWithArgs(realExe, appDir, "--play", true, false));
                string icoLnk2 = Path.Combine(icoDir, "copy2.lnk");
                File.WriteAllBytes(icoLnk2, BuildSyntheticLnkWithArgs(deskLnk, deskDir, null, true, false));
                string icoLnk1 = Path.Combine(icoDir, "copy1.lnk");
                File.WriteAllBytes(icoLnk1, BuildSyntheticLnkWithArgs(icoLnk2, icoDir, null, true, false));

                var sDef = new Settings();
                Runner.CheckEq("OpenContainingFolderMode default is 1 (skip ico)", "1", sDef.OpenContainingFolderMode.ToString());

                string ini = Path.Combine(tmp, "settings.ini");
                sDef.OpenContainingFolderMode = 2;
                sDef.Save(ini);
                Runner.CheckEq("OpenContainingFolderMode round-trip 2", "2", Settings.Load(ini).OpenContainingFolderMode.ToString());
                sDef.OpenContainingFolderMode = 0;
                sDef.Save(ini);
                Runner.CheckEq("OpenContainingFolderMode round-trip 0", "0", Settings.Load(ini).OpenContainingFolderMode.ToString());
                File.WriteAllText(ini, "[Settings]\r\nOpenContainingFolderMode=9\r\n");
                Runner.CheckEq("OpenContainingFolderMode clamps high to 2", "2", Settings.Load(ini).OpenContainingFolderMode.ToString());
                File.WriteAllText(ini, "[Settings]\r\nOpenContainingFolderMode=-3\r\n");
                Runner.CheckEq("OpenContainingFolderMode clamps low to 0", "0", Settings.Load(ini).OpenContainingFolderMode.ToString());

                Runner.CheckEq("ResolveRevealPath mode 0 stays in ico", icoLnk1, MainForm.ResolveRevealPath(icoLnk1, 0, icoDir));
                Runner.CheckEq("ResolveRevealPath mode 1 skips all ico hops to deskLnk", deskLnk, MainForm.ResolveRevealPath(icoLnk1, 1, icoDir));
                Runner.CheckEq("ResolveRevealPath mode 2 resolves to final exe", realExe, MainForm.ResolveRevealPath(icoLnk1, 2, icoDir));
                Runner.CheckEq("ResolveRevealPath plain file unchanged mode 1", realExe, MainForm.ResolveRevealPath(realExe, 1, icoDir));
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        private static void TestLnkDetailsArgumentsAndChainSteps()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "tilettes_chain_" + Guid.NewGuid().ToString("N"));
            string icoDir = Path.Combine(tmp, "ico");
            string midDir = Path.Combine(tmp, "mid");
            string appDir = Path.Combine(tmp, "app");
            Directory.CreateDirectory(icoDir);
            Directory.CreateDirectory(midDir);
            Directory.CreateDirectory(appDir);
            try
            {
                string realExe = Path.Combine(appDir, "tool.exe");
                File.WriteAllText(realExe, "exe");

                byte[] uniBytes = BuildSyntheticLnkWithArgs(realExe, appDir, "--mode=fast --log \"C:\\a b\\x.log\"", true, true);
                MainForm.LnkDetails dUni = MainForm.ParseLnkDetailsFromBytes(uniBytes);
                Runner.CheckEq("ParseLnkDetails unicode target with IDList", realExe, dUni.Target);
                Runner.CheckEq("ParseLnkDetails unicode args with IDList", "--mode=fast --log \"C:\\a b\\x.log\"", dUni.Arguments);

                byte[] ansiBytes = BuildSyntheticLnkWithArgs(realExe, appDir, "-quiet -n 5", false, true);
                MainForm.LnkDetails dAnsi = MainForm.ParseLnkDetailsFromBytes(ansiBytes);
                Runner.CheckEq("ParseLnkDetails ansi target with IDList", realExe, dAnsi.Target);
                Runner.CheckEq("ParseLnkDetails ansi args with IDList", "-quiet -n 5", dAnsi.Arguments);

                // Truncated/corrupt buffer must not throw
                MainForm.LnkDetails dBad = MainForm.ParseLnkDetailsFromBytes(new byte[] { 0x4C, 0, 0, 0, 1, 2 });
                Runner.Check("ParseLnkDetails truncated returns empty", string.IsNullOrEmpty(dBad.Target) && string.IsNullOrEmpty(dBad.Arguments), "");

                // Header-only LinkInfo (linkInfoSize == 0x1C) must NOT eat StringData args,
                // and LinkInfoFlags == 0x02 (network-only) must NOT read garbage LocalBasePath.
                using (var msH = new MemoryStream())
                using (var bwH = new BinaryWriter(msH))
                {
                    byte[] hdr = new byte[0x4C];
                    hdr[0] = 0x4C;
                    int fl = 0x02 | 0x20 | 0x80; // HasLinkInfo | HasArguments | IsUnicode
                    hdr[0x14] = (byte)fl;
                    bwH.Write(hdr);
                    bwH.Write(0x1C); // linkInfoSize == 0x1C (minimal header only)
                    bwH.Write(0x1C); // linkInfoHeaderSize
                    bwH.Write(0x02); // CommonNetworkRelativeLinkAndPathSuffix only (no local base)
                    bwH.Write(0);    // VolumeIDOffset
                    bwH.Write(0x08); // Non-zero bogus offset inside header
                    bwH.Write(0);
                    bwH.Write(0);
                    string hArgs = "--from-header-only";
                    bwH.Write((ushort)hArgs.Length);
                    bwH.Write(Encoding.Unicode.GetBytes(hArgs));
                    var dHdrOnly = MainForm.ParseLnkDetailsFromBytes(msH.ToArray());
                    Runner.Check("ParseLnkDetails header-only LinkInfo ignores bogus local path", string.IsNullOrEmpty(dHdrOnly.Target), dHdrOnly.Target ?? "");
                    Runner.CheckEq("ParseLnkDetails header-only LinkInfo preserves StringData args", hArgs, dHdrOnly.Arguments);
                }

                // Unicode LocalBasePathOffsetUnicode + CommonPathSuffixUnicode ("C:\" + "Windows\\notepad.exe")
                using (var msU = new MemoryStream())
                using (var bwU = new BinaryWriter(msU))
                {
                    byte[] hdr = new byte[0x4C];
                    hdr[0] = 0x4C;
                    int fl = 0x02 | 0x20 | 0x80; // HasLinkInfo | HasArguments | IsUnicode
                    hdr[0x14] = (byte)fl;
                    bwU.Write(hdr);
                    byte[] baseAnsi = Encoding.Default.GetBytes("C:\\\0");
                    byte[] sufAnsi = Encoding.Default.GetBytes("Windows\\notepad.exe\0");
                    byte[] baseUni = Encoding.Unicode.GetBytes("C:\\\0");
                    byte[] sufUni = Encoding.Unicode.GetBytes("Windows\\notepad.exe\0");
                    int liHdrSize = 0x24;
                    int offBaseA = liHdrSize;
                    int offSufA = offBaseA + baseAnsi.Length;
                    int offBaseU = offSufA + sufAnsi.Length;
                    int offSufU = offBaseU + baseUni.Length;
                    int liSize = offSufU + sufUni.Length;
                    bwU.Write(liSize);
                    bwU.Write(liHdrSize);
                    bwU.Write(1); // VolumeIDAndLocalBasePath
                    bwU.Write(0);
                    bwU.Write(offBaseA);
                    bwU.Write(0);
                    bwU.Write(offSufA);
                    bwU.Write(offBaseU);
                    bwU.Write(offSufU);
                    bwU.Write(baseAnsi);
                    bwU.Write(sufAnsi);
                    bwU.Write(baseUni);
                    bwU.Write(sufUni);
                    string uArgs = "-u";
                    bwU.Write((ushort)uArgs.Length);
                    bwU.Write(Encoding.Unicode.GetBytes(uArgs));
                    var dUni2 = MainForm.ParseLnkDetailsFromBytes(msU.ToArray());
                    Runner.CheckEq("ParseLnkDetails unicode base+suffix", "C:\\Windows\\notepad.exe", dUni2.Target);
                    Runner.CheckEq("ParseLnkDetails unicode base+suffix args", "-u", dUni2.Arguments);
                }

                string midLnk = Path.Combine(midDir, "tool.lnk");
                File.WriteAllBytes(midLnk, uniBytes);
                string icoLnk = Path.Combine(icoDir, "tool_copy.lnk");
                File.WriteAllBytes(icoLnk, BuildSyntheticLnkWithArgs(midLnk, midDir, "", true, false));

                var steps = MainForm.BuildLnkChainSteps(icoLnk, icoDir);
                Runner.CheckEq("BuildLnkChainSteps returns 3 steps", "3", steps.Count.ToString());
                Runner.CheckEq("Step 0 category ico", "ico", steps[0].Category);
                Runner.CheckEq("Step 1 category lnk", "lnk", steps[1].Category);
                Runner.CheckEq("Step 1 args preserved", "--mode=fast --log \"C:\\a b\\x.log\"", steps[1].Arguments);
                Runner.CheckEq("Step 2 category target", "target", steps[2].Category);
                Runner.CheckEq("Step 2 carries launch args", "--mode=fast --log \"C:\\a b\\x.log\"", steps[2].Arguments);

                // Cycle guard
                string cycA = Path.Combine(midDir, "a.lnk");
                string cycB = Path.Combine(midDir, "b.lnk");
                File.WriteAllBytes(cycA, BuildSyntheticLnkWithArgs(cycB, midDir, null, true, false));
                File.WriteAllBytes(cycB, BuildSyntheticLnkWithArgs(cycA, midDir, null, true, false));
                var cycSteps = MainForm.BuildLnkChainSteps(cycA, icoDir);
                Runner.CheckEq("BuildLnkChainSteps cycle stops at 2", "2", cycSteps.Count.ToString());

                Runner.CheckEq("ShortenChainArgs collapses whitespace", "a b c", MainForm.ShortenChainArgs("  a\t\nb   c  ", 20));
                Runner.CheckEq("ShortenChainArgs truncates with ellipsis", "123456789…", MainForm.ShortenChainArgs("1234567890abcdef", 10));
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        private static void TestMovedGroupOriginAndPopupColumns()
        {
            var grp = new TileGroup { X = 2, Y = 1, W = 6, H = 3 };
            Point pNoOverlap = MainForm.ComputeMovedGroupOrigin(grp, new List<TileGroup>(), 16);
            Runner.CheckEq("MoveGroup no overlap keeps X", "2", pNoOverlap.X.ToString());
            Runner.CheckEq("MoveGroup no overlap keeps Y", "1", pNoOverlap.Y.ToString());

            var existing = new List<TileGroup> { new TileGroup { X = 0, Y = 1, W = 8, H = 4 } };
            Point pOverlap = MainForm.ComputeMovedGroupOrigin(grp, existing, 16);
            Runner.CheckEq("MoveGroup overlap finds highest open slot on right X", "8", pOverlap.X.ToString());
            Runner.CheckEq("MoveGroup overlap finds highest open slot Y", "1", pOverlap.Y.ToString());

            var grpRight = new TileGroup { X = 14, Y = 2, W = 6, H = 3 };
            Point pClamp = MainForm.ComputeMovedGroupOrigin(grpRight, new List<TileGroup>(), 16);
            Runner.CheckEq("MoveGroup clamps X inside cols", "10", pClamp.X.ToString());

            var looseItems = new List<ShortcutItem> { new ShortcutItem { GridX = 3, GridY = 2, Size = 2 } };
            Point pLoose = MainForm.ComputeMovedGroupOrigin(grp, new List<TileGroup>(), looseItems, 16, 20);
            Runner.CheckEq("MoveGroup avoids loose item by shifting right at Y=1", "5", pLoose.X.ToString());
            Runner.CheckEq("MoveGroup avoids loose item stays high at Y=1", "1", pLoose.Y.ToString());

            var tallGroups = new List<TileGroup> { new TileGroup { X = 0, Y = 1, W = 8, H = 18 } };
            Point pTallOpenRight = MainForm.ComputeMovedGroupOrigin(grp, tallGroups, null, 16, 20);
            Runner.CheckEq("MoveGroup uses open right column above bottom X", "8", pTallOpenRight.X.ToString());
            Runner.CheckEq("MoveGroup uses open right column above bottom Y", "1", pTallOpenRight.Y.ToString());

            var fullWidthTall = new List<TileGroup>
            {
                new TileGroup { X = 0, Y = 1, W = 8, H = 18 },
                new TileGroup { X = 8, Y = 1, W = 8, H = 18 }
            };
            Point pRowCap = MainForm.ComputeMovedGroupOrigin(grp, fullWidthTall, null, 16, 20);
            Runner.CheckEq("MoveGroup pushes below full-width groups instead of overlapping", "19", pRowCap.Y.ToString());

            // CreateGroup near cursor
            Point pNewAtCursor = MainForm.ComputeNewGroupOrigin(6, 5, 8, 3, existing, null, 16, 16);
            Runner.CheckEq("NewGroup places directly at free cursor X", "6", pNewAtCursor.X.ToString());
            Runner.CheckEq("NewGroup places directly at free cursor Y", "5", pNewAtCursor.Y.ToString());
            Point pNewFallback = MainForm.ComputeNewGroupOrigin(1, 2, 8, 3, existing, null, 16, 16);
            Runner.CheckEq("NewGroup picks nearest free slot avoiding overlap", "1", pNewFallback.X.ToString());
            Runner.CheckEq("NewGroup nearest free slot Y=5", "5", pNewFallback.Y.ToString());

            // Default border width = 2px
            Runner.CheckEq("TileGroup default BorderWidth is 2", "2", new TileGroup().BorderWidth.ToString());
            Runner.CheckEq("Settings GroupDefaultBorderWidth is 2", "2", new Settings().GroupDefaultBorderWidth.ToString());

            // ContentBottomRow: empty = 1, groups + items max
            Runner.CheckEq("ContentBottomRow empty returns 1", "1", MainForm.ComputeContentBottomRow(null, null).ToString());
            Runner.CheckEq("ContentBottomRow uses max of groups and items", "19",
                MainForm.ComputeContentBottomRow(tallGroups, looseItems).ToString());

            // MoveItemsToTab placement: keeps exact coords when all fit
            var moveFit = new List<ShortcutItem>
            {
                new ShortcutItem { GridX = 0, GridY = 0, Size = 2 },
                new ShortcutItem { GridX = 6, GridY = 0, Size = 2 }
            };
            var posFit = MainForm.ComputeMovedItemsPositions(moveFit, looseItems, null, 16, 16);
            Runner.CheckEq("MoveItems keeps X0 when free", "0", posFit[0].X.ToString());
            Runner.CheckEq("MoveItems keeps Y0 when free", "0", posFit[0].Y.ToString());
            Runner.CheckEq("MoveItems keeps X1 when free", "6", posFit[1].X.ToString());

            // MoveItemsToTab placement: collision packs ALL below existing content (bottom = max(4, 5) = 5)
            var moveCollide = new List<ShortcutItem>
            {
                new ShortcutItem { GridX = 3, GridY = 2, Size = 2 }, // overlaps looseItems (3,2,2x2)
                new ShortcutItem { GridX = 10, GridY = 0, Size = 4 }
            };
            var posCollide = MainForm.ComputeMovedItemsPositions(moveCollide, looseItems, existing, 6, 16);
            Runner.CheckEq("MoveItems collision starts at x=0", "0", posCollide[0].X.ToString());
            Runner.CheckEq("MoveItems collision starts below content", "5", posCollide[0].Y.ToString());
            Runner.CheckEq("MoveItems collision places next beside when fits", "2", posCollide[1].X.ToString());
            Runner.CheckEq("MoveItems collision same row when fits", "5", posCollide[1].Y.ToString());

            // MoveItemsToTab collision with EMPTY targetGroup must NOT drop inside group
            var emptyGrp = new List<TileGroup> { new TileGroup { X = 0, Y = 1, W = 6, H = 4 } };
            var intoGrp = new List<ShortcutItem> { new ShortcutItem { GridX = 1, GridY = 1, Size = 2 } };
            var posGrpCollide = MainForm.ComputeMovedItemsPositions(intoGrp, null, emptyGrp, 16, 16);
            Runner.CheckEq("MoveItems avoids empty group (moves below)", "5", posGrpCollide[0].Y.ToString());

            // MoveItemsToTab self-collision + row wrap + empty/null list
            var selfCol = new List<ShortcutItem>
            {
                new ShortcutItem { GridX = 0, GridY = 0, Size = 4 },
                new ShortcutItem { GridX = 2, GridY = 0, Size = 4 }
            };
            var posWrap = MainForm.ComputeMovedItemsPositions(selfCol, null, null, 6, 16);
            Runner.CheckEq("MoveItems self-collision wraps row x=0", "0", posWrap[1].X.ToString());
            Runner.CheckEq("MoveItems self-collision wraps row y=5", "5", posWrap[1].Y.ToString());
            Runner.CheckEq("MoveItems null returns empty", "0",
                MainForm.ComputeMovedItemsPositions(null, null, null, 16, 16).Count.ToString());

            // Search row height helper: never clips box + bottom margin
            Runner.CheckEq("SearchRowHeight floor 31", "31", MainForm.ComputeSearchRowHeight(9, 5, 18).ToString());
            Runner.CheckEq("SearchRowHeight accommodates tall box", "45", MainForm.ComputeSearchRowHeight(14, 5, 34).ToString());

            Runner.CheckEq("PopupCols default cap 4 for 10 items", "4", FolderPopupForm.ComputePopupColumns(4, 10).ToString());
            Runner.CheckEq("PopupCols custom 6 for 10 items", "6", FolderPopupForm.ComputePopupColumns(6, 10).ToString());
            Runner.CheckEq("PopupCols caps at item count", "3", FolderPopupForm.ComputePopupColumns(8, 3).ToString());
            Runner.CheckEq("PopupCols invalid 0 falls back to 4", "4", FolderPopupForm.ComputePopupColumns(0, 10).ToString());
            Runner.CheckEq("PopupCols high 99 clamps to 12", "12", FolderPopupForm.ComputePopupColumns(99, 20).ToString());
            Runner.CheckEq("PopupCols empty folder returns 1", "1", FolderPopupForm.ComputePopupColumns(5, 0).ToString());
        }

        private static void TestIsWindowCoveringMonitor()
        {
            Runner.Check("Fullscreen exact match", MainForm.IsWindowCoveringMonitor(0, 0, 1920, 1080, 0, 0, 1920, 1080), "");
            Runner.Check("Fullscreen slight overscan", MainForm.IsWindowCoveringMonitor(-8, -8, 1928, 1088, 0, 0, 1920, 1080), "");
            Runner.Check("Windowed smaller false", !MainForm.IsWindowCoveringMonitor(100, 100, 1280, 720, 0, 0, 1920, 1080), "");
            Runner.Check("Maximized above taskbar false", !MainForm.IsWindowCoveringMonitor(0, 0, 1920, 1040, 0, 0, 1920, 1080), "");
            Runner.Check("Empty rect false", !MainForm.IsWindowCoveringMonitor(0, 0, 0, 0, 0, 0, 1920, 1080), "");
        }

        private static void TestSearchFontsAndPopupColsSettingsRoundTrip()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "tilettes_sfont_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string ini = Path.Combine(tmp, "settings.ini");
                var s = new Settings();
                Runner.CheckEq("FolderPopupColumns default 4", "4", s.FolderPopupColumns.ToString());
                Runner.CheckEq("SearchBoxFontName default Segoe UI", "Segoe UI", s.SearchBoxFontName);
                Runner.CheckEq("SearchResultsFontName default Segoe UI", "Segoe UI", s.SearchResultsFontName);

                s.FolderPopupColumns = 7;
                s.SearchBoxFontSize = 16;
                s.SearchBoxFontName = "Consolas";
                s.SearchBoxFontColor = "#112233";
                s.SearchResultsFontSize = 13;
                s.SearchResultsFontName = "Tahoma";
                s.SearchResultsFontColor = "#445566";
                s.Save(ini);

                var loaded = Settings.Load(ini);
                Runner.CheckEq("FolderPopupColumns round-trip", "7", loaded.FolderPopupColumns.ToString());
                Runner.CheckEq("SearchBoxFontSize round-trip", "16", loaded.SearchBoxFontSize.ToString());
                Runner.CheckEq("SearchBoxFontName round-trip", "Consolas", loaded.SearchBoxFontName);
                Runner.CheckEq("SearchBoxFontColor round-trip", "#112233", loaded.SearchBoxFontColor);
                Runner.CheckEq("SearchResultsFontSize round-trip", "13", loaded.SearchResultsFontSize.ToString());
                Runner.CheckEq("SearchResultsFontName round-trip", "Tahoma", loaded.SearchResultsFontName);
                Runner.CheckEq("SearchResultsFontColor round-trip", "#445566", loaded.SearchResultsFontColor);

                File.WriteAllText(ini, "[Settings]\r\nFolderPopupColumns=0\r\n");
                Runner.CheckEq("FolderPopupColumns clamps low to 1", "1", Settings.Load(ini).FolderPopupColumns.ToString());
                File.WriteAllText(ini, "[Settings]\r\nFolderPopupColumns=99\r\n");
                Runner.CheckEq("FolderPopupColumns clamps high to 12", "12", Settings.Load(ini).FolderPopupColumns.ToString());
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        private static void TestCopyItemsAndGroupToTab()
        {
            // 1) ShortcutItem.Clone deep copies fields and nested children independently
            var child = new ShortcutItem { Name = "Child", Path = @"C:\child.exe", GridX = 1, GridY = 2, Size = 1, ShortDescription = "desc" };
            var orig = new ShortcutItem
            {
                Name = "Orig",
                Path = @"C:\orig.exe",
                X = 15,
                Y = 25,
                GridX = 2,
                GridY = 1,
                Size = 2,
                IsFolder = true,
                CustomIconPath = @"C:\icon.ico",
                ShortDescription = "note",
                Src = "file:orig",
                IsUwp = true,
                AuraColor = "FF00AA",
                AuraAlpha = 180,
                Children = new List<ShortcutItem> { child }
            };
            var clone = orig.Clone();
            Runner.Check("ShortcutItem clone is distinct instance", !ReferenceEquals(orig, clone), "");
            Runner.Check("ShortcutItem clone child is distinct instance", !ReferenceEquals(orig.Children[0], clone.Children[0]), "");
            clone.Name = "Changed";
            clone.Children[0].Name = "ChildChanged";
            Runner.CheckEq("Original item name untouched", "Orig", orig.Name);
            Runner.CheckEq("Original child name untouched", "Child", orig.Children[0].Name);
            Runner.CheckEq("Cloned AuraColor preserved", "FF00AA", clone.AuraColor);
            Runner.CheckEq("Cloned AuraAlpha preserved", "180", clone.AuraAlpha.ToString());
            Runner.CheckEq("Cloned IsUwp preserved", "True", clone.IsUwp.ToString());
            Runner.CheckEq("Cloned CustomIconPath preserved", @"C:\icon.ico", clone.CustomIconPath);

            // 2) TileGroup.Clone copies all style and layout fields independently
            var gOrig = new TileGroup
            {
                Name = "Tools",
                X = 1, Y = 2, W = 6, H = 3,
                FixedW = 6, FixedH = 3,
                BgColor = "112233", BgAlpha = 120,
                BorderWidth = 3, CornerRadius = 8,
                KeepTileBg = true,
                FontName = "Segoe UI", FontSize = 11,
                FontStyle = "Bold", FontAlign = "Center", FontColor = "FFFFFF"
            };
            var gClone = gOrig.Clone();
            Runner.Check("TileGroup clone is distinct instance", !ReferenceEquals(gOrig, gClone), "");
            gClone.Name = "Other";
            gClone.X = 5;
            Runner.CheckEq("Original group name untouched", "Tools", gOrig.Name);
            Runner.CheckEq("Original group X untouched", "1", gOrig.X.ToString());
            Runner.CheckEq("Cloned group KeepTileBg preserved", "True", gClone.KeepTileBg.ToString());
            Runner.CheckEq("Cloned group BorderWidth preserved", "3", gClone.BorderWidth.ToString());
            Runner.CheckEq("Cloned group FontColor preserved", "FFFFFF", gClone.FontColor);

            // 3) CopyItemsToTab keeps original on fromTab and places independent clone on toTab
            string tmp = Path.Combine(Path.GetTempPath(), "tilettes_copy_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            string prevLog = AppLog.OverridePath;
            AppLog.OverridePath = Path.Combine(tmp, "test.log");
            try
            {
                var mf = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
                var st = new Settings { GridColumns = 8, GridRows = 8, GridExtraRows = 0 };
                var fromTab = new TabData { Name = "From", IsGridLayout = true };
                var toTab = new TabData { Name = "To", IsGridLayout = true };
                var freeTab = new TabData { Name = "Free", IsGridLayout = false };
                var rec = new Records();
                rec.Tabs.Add(fromTab);
                rec.Tabs.Add(toTab);
                rec.Tabs.Add(freeTab);

                var itemA = new ShortcutItem { Name = "AppA", Path = @"C:\a.exe", GridX = 0, GridY = 1, Size = 2, X = -1, Y = -1 };
                fromTab.Items.Add(itemA);
                var blocker = new ShortcutItem { Name = "Blocker", Path = @"C:\b.exe", GridX = 0, GridY = 1, Size = 2 };
                toTab.Items.Add(blocker);

                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(MainForm).GetField("settings", flags).SetValue(mf, st);
                typeof(MainForm).GetField("records", flags).SetValue(mf, rec);
                typeof(MainForm).GetField("recordsPath", flags).SetValue(mf, Path.Combine(tmp, "records.xml"));
                typeof(MainForm).GetField("multiSelection", flags).SetValue(mf, new List<ShortcutItem> { itemA });
                var nav = new Dictionary<TabData, Stack<ShortcutItem>>();
                nav[fromTab] = new Stack<ShortcutItem>();
                nav[toTab] = new Stack<ShortcutItem>();
                nav[freeTab] = new Stack<ShortcutItem>();
                typeof(MainForm).GetField("tabNavigations", flags).SetValue(mf, nav);

                mf.CopyItemsToTab(new List<ShortcutItem> { itemA }, fromTab, toTab);
                Runner.CheckEq("CopyItems leaves original on fromTab", "1", fromTab.Items.Count.ToString());
                Runner.CheckEq("CopyItems adds clone to toTab", "2", toTab.Items.Count.ToString());
                Runner.Check("CopyItems adds distinct instance", !ReferenceEquals(fromTab.Items[0], toTab.Items[1]), "");
                Runner.CheckEq("CopyItems avoids blocker on toTab (packed below)", "3", toTab.Items[1].GridY.ToString());
                Runner.CheckEq("CopyItems keeps original GridY on fromTab", "1", fromTab.Items[0].GridY.ToString());

                // Free-layout target keeps original untouched and defaults negative coords to 30
                mf.CopyItemsToTab(new List<ShortcutItem> { itemA }, fromTab, freeTab);
                Runner.CheckEq("CopyItems to free tab leaves fromTab", "1", fromTab.Items.Count.ToString());
                Runner.CheckEq("CopyItems to free tab adds item", "1", freeTab.Items.Count.ToString());
                Runner.CheckEq("CopyItems to free tab sets default X", "30", freeTab.Items[0].X.ToString());
                Runner.CheckEq("CopyItems to free tab sets default Y", "30", freeTab.Items[0].Y.ToString());

                // 4) CopyGroupToTab keeps group + members on fromTab and places shifted clones on toTab
                var grp = new TileGroup { Name = "G1", X = 0, Y = 1, W = 4, H = 3 };
                fromTab.EnsureGroups().Add(grp);
                var gMember = new ShortcutItem { Name = "M1", Path = @"C:\m1.exe", GridX = 1, GridY = 2, Size = 1 };
                fromTab.Items.Add(gMember);

                mf.CopyGroupToTab(fromTab, toTab, grp);
                Runner.CheckEq("CopyGroup leaves group on fromTab", "1", fromTab.Groups.Count.ToString());
                Runner.CheckEq("CopyGroup leaves members on fromTab", "2", fromTab.Items.Count.ToString());
                Runner.CheckEq("CopyGroup adds group clone to toTab", "1", toTab.Groups.Count.ToString());
                Runner.Check("CopyGroup group is distinct instance", !ReferenceEquals(grp, toTab.Groups[0]), "");
                var copiedGroup = toTab.Groups[0];
                Runner.CheckEq("CopyGroup shifts group to highest open slot X", "2", copiedGroup.X.ToString());
                Runner.CheckEq("CopyGroup shifts group to highest open slot Y", "1", copiedGroup.Y.ToString());
                var copiedMember = toTab.Items[toTab.Items.Count - 1];
                Runner.Check("CopyGroup member is distinct instance", !ReferenceEquals(gMember, copiedMember), "");
                Runner.CheckEq("CopyGroup preserves member X offset", (copiedGroup.X + 1).ToString(), copiedMember.GridX.ToString());
                Runner.CheckEq("CopyGroup preserves member Y offset", (copiedGroup.Y + 1).ToString(), copiedMember.GridY.ToString());
                Runner.CheckEq("CopyGroup leaves original member Y untouched", "2", gMember.GridY.ToString());

                // 5) MoveGroupToTab still removes group + members from fromTab
                mf.MoveGroupToTab(fromTab, toTab, grp);
                Runner.CheckEq("MoveGroup removes group from fromTab", "0", fromTab.Groups.Count.ToString());
                Runner.CheckEq("MoveGroup removes members from fromTab", "0", fromTab.Items.Count.ToString());
                Runner.CheckEq("MoveGroup adds second group to toTab", "2", toTab.Groups.Count.ToString());
            }
            finally
            {
                AppLog.OverridePath = prevLog;
                try { Directory.Delete(tmp, true); } catch { }
            }
        }

        private static void TestDeleteGroupOptions()
        {
            // Null and zero-size guards
            Runner.CheckEq("CountGroupMembers null returns 0", "0", MainForm.CountGroupMembers(null, null).ToString());
            Runner.CheckEq("RemoveGroupFromTab null returns 0", "0", MainForm.RemoveGroupFromTab(null, null, true).ToString());
            var nullItemsTab = new TabData { Name = "Empty", IsGridLayout = true, Items = null };
            var zeroGrp = new TileGroup { Name = "Z", X = 0, Y = 0, W = 0, H = 0 };
            nullItemsTab.EnsureGroups().Add(zeroGrp);
            Runner.CheckEq("CountGroupMembers null items returns 0", "0", MainForm.CountGroupMembers(nullItemsTab, zeroGrp).ToString());
            Runner.CheckEq("RemoveGroupFromTab null items returns 0", "0", MainForm.RemoveGroupFromTab(nullItemsTab, zeroGrp, true).ToString());
            Runner.CheckEq("RemoveGroupFromTab null items still removes group", "0", nullItemsTab.Groups.Count.ToString());
            var clampTab = new TabData { Name = "Clamp", IsGridLayout = true };
            var clampGrp = new TileGroup { Name = "C", X = 2, Y = 2, W = 0, H = 0 };
            clampTab.EnsureGroups().Add(clampGrp);
            clampTab.Items.Add(new ShortcutItem { Name = "AtOrigin", GridX = 2, GridY = 2, Size = 1 });
            Runner.CheckEq("CountGroupMembers clamps 0x0 to 1x1", "1", MainForm.CountGroupMembers(clampTab, clampGrp).ToString());

            // Setup tab with 1 group covering X:[1..4], Y:[2..4] (W=4, H=3)
            var tab = new TabData { Name = "Work", IsGridLayout = true };
            var grp = new TileGroup { Name = "Dev", X = 1, Y = 2, W = 4, H = 3 };
            tab.EnsureGroups().Add(grp);

            var inside1 = new ShortcutItem { Name = "In1", GridX = 1, GridY = 2, Size = 1 }; // top-left corner inside
            var inside2 = new ShortcutItem { Name = "In2", GridX = 4, GridY = 4, Size = 1 }; // bottom-right corner inside
            var outsideRight = new ShortcutItem { Name = "OutR", GridX = 5, GridY = 2, Size = 1 }; // exclusive edge X=X+W
            var outsideBottom = new ShortcutItem { Name = "OutB", GridX = 2, GridY = 5, Size = 1 }; // exclusive edge Y=Y+H
            var outsideLeft = new ShortcutItem { Name = "OutL", GridX = 0, GridY = 3, Size = 1 };
            tab.Items.AddRange(new[] { inside1, inside2, outsideRight, outsideBottom, outsideLeft });

            Runner.CheckEq("CountGroupMembers counts only inside tiles", "2", MainForm.CountGroupMembers(tab, grp).ToString());

            // Mode 1: delete group only — tiles remain untouched
            int removedOnly = MainForm.RemoveGroupFromTab(tab, grp, false);
            Runner.CheckEq("RemoveGroupOnly returns 0 removed items", "0", removedOnly.ToString());
            Runner.CheckEq("RemoveGroupOnly removes group", "0", tab.Groups.Count.ToString());
            Runner.CheckEq("RemoveGroupOnly keeps all items", "5", tab.Items.Count.ToString());

            // Mode 2: delete group with shortcuts — removes only members inside the group rect
            tab.EnsureGroups().Add(grp);
            int removedWith = MainForm.RemoveGroupFromTab(tab, grp, true);
            Runner.CheckEq("RemoveGroupWithItems removes 2 members", "2", removedWith.ToString());
            Runner.CheckEq("RemoveGroupWithItems removes group", "0", tab.Groups.Count.ToString());
            Runner.CheckEq("RemoveGroupWithItems keeps 3 outside items", "3", tab.Items.Count.ToString());
            Runner.Check("RemoveGroupWithItems kept OutR", tab.Items.Contains(outsideRight), "");
            Runner.Check("RemoveGroupWithItems kept OutB", tab.Items.Contains(outsideBottom), "");
            Runner.Check("RemoveGroupWithItems kept OutL", tab.Items.Contains(outsideLeft), "");
        }
    }
}
