using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

namespace WinPanel.Tests
{
    public static class Runner
    {
        private static int passed;
        private static int failed;
        private static readonly List<string> failures = new List<string>();
        internal static string tempDir;

        public static int RunAll()
        {
            return RunAll(null);
        }

        // Runs only the groups whose name contains 'filter' (case-insensitive).
        // Null/empty filter runs everything.
        public static int RunAll(string filter)
        {
            passed = 0;
            failed = 0;
            failures.Clear();
            anyGroupRun = false;
            Stopwatch totalSw = Stopwatch.StartNew();

            tempDir = Path.Combine(Path.GetTempPath(), "tilettes_ut_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string prevLogPath = AppLog.OverridePath;
            string prevBookmarksPath = MiniExplorerForm.BookmarksPathOverride;
            AppLog.OverridePath = Path.Combine(tempDir, "test_log.txt");
            MiniExplorerForm.BookmarksPathOverride = Path.Combine(tempDir, "test_bookmarks.xml");
            try
            {
                Group(filter, "TestFolderOpenArgs", TestFolderOpenArgs);
                Group(filter, "TestConsolePresetHelpers", TestConsolePresetHelpers);
                Group(filter, "TestSplitCommandTemplate", TestSplitCommandTemplate);
                Group(filter, "TestResolveConsoleExecutable", TestResolveConsoleExecutable);
                Group(filter, "TestIniFileReadRaw", TestIniFileReadRaw);
                Group(filter, "TestLnkParsingAndResolution", TestLnkParsingAndResolution);
                Group(filter, "TestMiniExplorerHelpers", TestMiniExplorerHelpers);
                Group(filter, "TestConsoleHostPrefixValidation", TestConsoleHostPrefixValidation);
                Group(filter, "TestLocalizationTables", TestLocalizationTables);
                Group(filter, "TestSearchCore", TestSearchCore);
                Group(filter, "TestRecordsRoundTrip", TestRecordsRoundTrip);
                Group(filter, "TestZipRoundTrip", TestZipRoundTrip);
                Group(filter, "TestDataGuard", TestDataGuard);
                Group(filter, "TestSettingsRoundTrip", TestSettingsRoundTrip);
                Group(filter, "TestBookmarksAndFileTypes", TestBookmarksAndFileTypes);
                Group(filter, "TestHotkeyAndGrid", TestHotkeyAndGrid);
                if (RunExtraSuites(filter) > 0 || failed > 0) anyGroupRun = true;
            }
            finally
            {
                AppLog.OverridePath = prevLogPath;
                MiniExplorerForm.BookmarksPathOverride = prevBookmarksPath;
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }

            totalSw.Stop();
            Console.WriteLine("Tests passed: " + passed + ", failed: " + failed +
                " (" + totalSw.ElapsedMilliseconds + " ms)");
            if (failures.Count > 0)
            {
                foreach (string f in failures)
                    Console.WriteLine("  FAIL: " + f);
            }
            if (!string.IsNullOrEmpty(filter) && !anyGroupRun)
            {
                Console.WriteLine("No test group matches filter: " + filter);
                return 1;
            }
            return failed == 0 ? 0 : 1;
        }

        internal static void Check(string name, bool condition, string details)
        {
            if (condition)
            {
                passed++;
            }
            else
            {
                failed++;
                failures.Add(name + (string.IsNullOrEmpty(details) ? "" : " -> " + details));
            }
        }

        internal static void CheckEq(string name, string expected, string actual)
        {
            Check(name, string.Equals(expected, actual, StringComparison.Ordinal),
                "expected=<" + (expected ?? "null") + "> actual=<" + (actual ?? "null") + ">");
        }

        private static bool anyGroupRun;

        // Discovers extra suites in tests/Tests_*.cs: any public static class
        // named Tests_* with a public static int RunAll(string filter) method
        // returning how many of its groups actually ran. Such a suite filters
        // its own groups with MatchFilter and reports results via Check.
        private static int RunExtraSuites(string filter)
        {
            int ran = 0;
            Type[] types = Assembly.GetExecutingAssembly().GetTypes();
            foreach (Type t in types)
            {
                if (!t.IsPublic || !t.IsAbstract || !t.IsSealed) continue;
                if (!t.Name.StartsWith("Tests_", StringComparison.Ordinal)) continue;
                MethodInfo m = t.GetMethod("RunAll",
                    BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(string) }, null);
                if (m == null) continue;
                object r = m.Invoke(null, new object[] { filter });
                if (r is int) ran += (int)r;
            }
            return ran;
        }

        // Runs a single test group when it matches the filter and reports its duration.
        internal static bool Group(string filter, string name, Action body)
        {
            if (!MatchFilter(name, filter)) return false;
            anyGroupRun = true;
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                body();
            }
            finally
            {
                sw.Stop();
                Console.WriteLine("  [timing] " + name + ": " + sw.ElapsedMilliseconds + " ms");
            }
            return true;
        }

        internal static bool MatchFilter(string name, string filter)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            return name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void TestFolderOpenArgs()
        {
            CheckEq("FolderOpenArgs cmd root", "/K cd /d \"C:\\\"",
                MainForm.FolderOpenArgs("/K cd /d \"%1\"", "cmd.exe", "C:\\"));
            CheckEq("FolderOpenArgs cmd spaces", "/K cd /d \"D:\\My App\"",
                MainForm.FolderOpenArgs("/K cd /d \"%1\"", @"C:\Windows\System32\cmd.exe", @"D:\My App"));
            CheckEq("FolderOpenArgs wt root", "-d \"C:\\\\\"",
                MainForm.FolderOpenArgs("-d \"%1\"", "wt.exe", "C:\\"));
            CheckEq("FolderOpenArgs wt spaces", "-d \"D:\\My App\"",
                MainForm.FolderOpenArgs("-d \"%1\"", @"D:\Custom\wt.exe", @"D:\My App"));
            CheckEq("FolderOpenArgs ps apostrophe",
                "-NoExit -Command \"Set-Location -LiteralPath 'C:\\Users\\O''Brien'\"",
                MainForm.FolderOpenArgs("-NoExit -Command \"Set-Location -LiteralPath '%1'\"", "powershell.exe", @"C:\Users\O'Brien"));
            CheckEq("FolderOpenArgs ps root",
                "-NoExit -Command \"Set-Location -LiteralPath 'C:\\'\"",
                MainForm.FolderOpenArgs("-NoExit -Command \"Set-Location -LiteralPath '%1'\"", "powershell.exe", "C:\\"));
            CheckEq("FolderOpenArgs ps no placeholder", "-NoExit",
                MainForm.FolderOpenArgs("-NoExit", "powershell.exe", @"D:\My App"));
            CheckEq("FolderOpenArgs ps empty args", "",
                MainForm.FolderOpenArgs("", "pwsh.exe", @"D:\My App"));
            CheckEq("FolderOpenArgs literal %1 no double replace",
                "-d \"C:\\foo\\%1\\bar\"",
                MainForm.FolderOpenArgs("-d \"%1\"", "wt.exe", @"C:\foo\%1\bar"));
            CheckEq("FolderOpenArgs ps literal %1 no double replace",
                "-NoExit -Command \"Set-Location -LiteralPath 'C:\\foo\\%1\\bar'\"",
                MainForm.FolderOpenArgs("-NoExit -Command \"Set-Location -LiteralPath '%1'\"", "powershell.exe", @"C:\foo\%1\bar"));
            CheckEq("FolderOpenArgs totalcmd default /O", "/O \"D:\\My App\"",
                MainForm.FolderOpenArgs("", @"C:\totalcmd\TOTALCMD64.EXE", @"D:\My App"));
            CheckEq("FolderOpenArgs custom bare root", "\"C:\\\\\"",
                MainForm.FolderOpenArgs("", @"D:\Tools\myterm.exe", "C:\\"));
        }

        private static void TestConsolePresetHelpers()
        {
            CheckEq("Compose empty exe", "", MainForm.ComposeFolderConsoleCommand("", "-d \"%1\""));
            CheckEq("Compose bare exe", "wt.exe -d \"%1\"", MainForm.ComposeFolderConsoleCommand("wt.exe", "-d \"%1\""));
            CheckEq("Compose spaced exe", "\"D:\\My Tools\\wt.exe\" -d \"%1\"",
                MainForm.ComposeFolderConsoleCommand(@"D:\My Tools\wt.exe", "-d \"%1\""));
            CheckEq("Compose already quoted", "\"D:\\My Tools\\wt.exe\" -d \"%1\"",
                MainForm.ComposeFolderConsoleCommand("\"D:\\My Tools\\wt.exe\"", "-d \"%1\""));
            CheckEq("Compose exe only", "powershell.exe", MainForm.ComposeFolderConsoleCommand("powershell.exe", "  "));

            CheckEq("Detect mini", "mini", MainForm.DetectFolderConsolePreset(""));
            CheckEq("Detect cmd", "cmd", MainForm.DetectFolderConsolePreset("cmd.exe"));
            CheckEq("Detect powershell", "powershell", MainForm.DetectFolderConsolePreset(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"));
            CheckEq("Detect pwsh", "powershell", MainForm.DetectFolderConsolePreset(@"C:\Program Files\PowerShell\7\pwsh.exe"));
            CheckEq("Detect wt", "wt", MainForm.DetectFolderConsolePreset("wt.exe"));
            CheckEq("Detect totalcmd", "totalcmd", MainForm.DetectFolderConsolePreset(@"C:\totalcmd\TOTALCMD64.EXE"));
            CheckEq("Detect custom", "custom", MainForm.DetectFolderConsolePreset(@"D:\Tools\alacritty.exe"));

            CheckEq("DetectFolderOpen explorer empty", "explorer", MainForm.DetectFolderOpenPreset(""));
            CheckEq("DetectFolderOpen explorer exe", "explorer", MainForm.DetectFolderOpenPreset(@"C:\Windows\explorer.exe"));
            CheckEq("DetectFolderOpen totalcmd", "totalcmd", MainForm.DetectFolderOpenPreset(@"C:\totalcmd\TOTALCMD64.EXE"));
            CheckEq("DetectFolderOpen custom", "custom", MainForm.DetectFolderOpenPreset(@"D:\Tools\dopus.exe"));
        }

        private static void TestSplitCommandTemplate()
        {
            string exe, rest;
            Check("Split empty false", !MainForm.SplitCommandTemplate("  ", out exe, out rest), "");

            Check("Split quoted spaced exe", MainForm.SplitCommandTemplate("\"D:\\My Tools\\wt.exe\" -d \"%1\"", out exe, out rest), "");
            CheckEq("Split quoted exe value", @"D:\My Tools\wt.exe", exe);
            CheckEq("Split quoted rest value", "-d \"%1\"", rest);

            string spacedDir = Path.Combine(tempDir, "My Tools");
            Directory.CreateDirectory(spacedDir);
            string fakeExe = Path.Combine(spacedDir, "term.exe");
            File.WriteAllText(fakeExe, "x");
            Check("Split unquoted spaced exe", MainForm.SplitCommandTemplate(fakeExe + " -d \"%1\"", out exe, out rest), "");
            CheckEq("Split unquoted spaced exe value", fakeExe, exe);
            CheckEq("Split unquoted spaced rest value", "-d \"%1\"", rest);

            Check("Split env var unquoted", MainForm.SplitCommandTemplate("%SystemRoot%\\System32\\cmd.exe /K cd /d \"%1\"", out exe, out rest), "");
            CheckEq("Split env var exe value", @"%SystemRoot%\System32\cmd.exe", exe);
            CheckEq("Split env var rest value", "/K cd /d \"%1\"", rest);

            Check("Split bare cmd.exe", MainForm.SplitCommandTemplate("cmd.exe /K cd /d \"%1\"", out exe, out rest), "");
            Check("Split bare cmd.exe resolved", !string.IsNullOrEmpty(exe) && exe.EndsWith("cmd.exe", StringComparison.OrdinalIgnoreCase), exe);
            CheckEq("Split bare cmd.exe rest", "/K cd /d \"%1\"", rest);
        }

        private static void TestResolveConsoleExecutable()
        {
            string cmd = MainForm.ResolveConsoleExecutable("cmd.exe");
            Check("Resolve cmd.exe", !string.IsNullOrEmpty(cmd) && File.Exists(cmd), cmd);

            string envCmd = MainForm.ResolveConsoleExecutable(@"%SystemRoot%\System32\cmd.exe");
            Check("Resolve env cmd.exe", !string.IsNullOrEmpty(envCmd) && File.Exists(envCmd), envCmd);

            string ps = MainForm.ResolveConsoleExecutable("powershell.exe");
            Check("Resolve powershell.exe", !string.IsNullOrEmpty(ps) && File.Exists(ps), ps);

            string missing = MainForm.ResolveConsoleExecutable(Path.Combine(tempDir, "does_not_exist.exe"));
            CheckEq("Resolve missing null", null, missing);
        }

        private static void TestIniFileReadRaw()
        {
            string longVal = new string('A', 320);
            string iniUtf8 = Path.Combine(tempDir, "utf8.ini");
            File.WriteAllText(iniUtf8,
                "[Other]\r\n" +
                "FolderConsole=wrong\r\n" +
                "[Settings]\r\n" +
                "FolderOpen=short\r\n" +
                "FolderOpenProgram=\"D:\\My Tools\\TOTALCMD64.EXE\" /O \"%1\"\r\n" +
                "FolderConsole=\"D:\\Проекты\\wt.exe\" -d \"%1\"\r\n" +
                "EmptyKey=\r\n" +
                "LongKey=" + longVal + "\r\n",
                new UTF8Encoding(false));
            var fUtf8 = new IniFile(iniUtf8);
            CheckEq("IniFile ReadRaw quotes preserved", "\"D:\\My Tools\\TOTALCMD64.EXE\" /O \"%1\"", fUtf8.ReadRaw("FolderOpenProgram"));
            CheckEq("IniFile ReadRaw UTF-8 Cyrillic", "\"D:\\Проекты\\wt.exe\" -d \"%1\"", fUtf8.ReadRaw("FolderConsole"));
            CheckEq("IniFile ReadRaw prefix exact", "short", fUtf8.ReadRaw("FolderOpen"));
            CheckEq("IniFile ReadRaw empty value", "", fUtf8.ReadRaw("EmptyKey"));
            CheckEq("IniFile ReadRaw missing key", null, fUtf8.ReadRaw("NoSuchKey"));
            CheckEq("IniFile ReadRaw >255 chars", longVal, fUtf8.ReadRaw("LongKey"));

            string iniUtf16 = Path.Combine(tempDir, "utf16.ini");
            File.WriteAllText(iniUtf16, "[Settings]\r\nFolderConsole=\"C:\\Папка\\app.exe\" -d \"%1\"\r\n", Encoding.Unicode);
            CheckEq("IniFile ReadRaw UTF-16 BOM", "\"C:\\Папка\\app.exe\" -d \"%1\"", new IniFile(iniUtf16).ReadRaw("FolderConsole"));

            string iniUtf8Bom = Path.Combine(tempDir, "utf8bom.ini");
            File.WriteAllText(iniUtf8Bom, "[Settings]\r\nFolderConsole=\"C:\\BOM\\wt.exe\"\r\n", new UTF8Encoding(true));
            CheckEq("IniFile ReadRaw UTF-8 BOM", "\"C:\\BOM\\wt.exe\"", new IniFile(iniUtf8Bom).ReadRaw("FolderConsole"));
        }

        private static void TestLnkParsingAndResolution()
        {
            string folder = Path.Combine(tempDir, "folder11");
            Directory.CreateDirectory(folder);
            string workDir = Path.Combine(tempDir, "workdir_existing");
            Directory.CreateDirectory(workDir);
            string appFile = Path.Combine(tempDir, "my_app.exe");
            File.WriteAllText(appFile, "fake");

            // 1. ANSI folder .lnk
            string lnkFolderAnsi = Path.Combine(tempDir, "folder_ansi.lnk");
            WriteSyntheticLnk(lnkFolderAnsi, folder, "", null, null, null);
            CheckEq("ParseLnk ANSI folder", folder, MainForm.ParseLnkLocalBasePath(lnkFolderAnsi));
            CheckEq("ResolveShortcutFolder ANSI quiet", folder, MainForm.ResolveShortcutFolder(lnkFolderAnsi, true));

            // 2. Drive root + ANSI CommonPathSuffix (regression: D:\ + folder11)
            string root = Path.GetPathRoot(folder);
            string suffix = folder.Substring(root.Length);
            string lnkRootAnsi = Path.Combine(tempDir, "root_ansi.lnk");
            WriteSyntheticLnk(lnkRootAnsi, root, suffix, null, null, null);
            CheckEq("ParseLnk root+ANSI suffix", folder, MainForm.ParseLnkLocalBasePath(lnkRootAnsi));

            // 3. Unicode LocalBasePath = root + empty Unicode suffix + ANSI CommonPathSuffix
            string lnkMixed = Path.Combine(tempDir, "root_mixed.lnk");
            WriteSyntheticLnk(lnkMixed, root, suffix, root, "", null);
            CheckEq("ParseLnk uni root + ANSI suffix fallback", folder, MainForm.ParseLnkLocalBasePath(lnkMixed));

            // 4. App .lnk with existing WorkingDirectory must NOT resolve as a folder
            string lnkApp = Path.Combine(tempDir, "app.lnk");
            WriteSyntheticLnk(lnkApp, appFile, "", null, null, workDir);
            CheckEq("ResolveShortcutFolder app quiet null", null, MainForm.ResolveShortcutFolder(lnkApp, true));
            CheckEq("ResolveShortcutFolder app loud null", null, MainForm.ResolveShortcutFolder(lnkApp, false));

            // 5. Missing app .lnk with extension + WorkingDirectory in quiet mode must return null
            string missingApp = Path.Combine(tempDir, "moved_app.exe");
            string lnkMissingApp = Path.Combine(tempDir, "missing_app.lnk");
            WriteSyntheticLnk(lnkMissingApp, missingApp, "", null, null, workDir);
            CheckEq("ResolveShortcutFolder missing app quiet null", null, MainForm.ResolveShortcutFolder(lnkMissingApp, true));

            // 6. COM-less / no-LinkInfo .lnk with WorkingDirectory in quiet mode must return null
            string lnkNoLinkInfo = Path.Combine(tempDir, "nolinkinfo.lnk");
            WriteSyntheticLnkNoLinkInfo(lnkNoLinkInfo, workDir);
            CheckEq("ResolveShortcutFolder no-LinkInfo quiet null", null, MainForm.ResolveShortcutFolder(lnkNoLinkInfo, true));

            // 7. ScanUtf16AbsolutePath picks longest existing directory over bare root
            byte[] scanBuf = BuildScanBuffer(new string[] { root, folder });
            CheckEq("ScanUtf16AbsolutePath prefers deeper dir", folder, MainForm.ScanUtf16AbsolutePath(scanBuf));

            // 8. Redirect chain .lnk -> .lnk -> folder
            string lnkHop1 = Path.Combine(tempDir, "hop1.lnk");
            WriteSyntheticLnk(lnkHop1, lnkFolderAnsi, "", null, null, null);
            CheckEq("ResolveLnkChain follows redirect", lnkFolderAnsi, MainForm.ResolveLnkChain(lnkHop1));
            CheckEq("ResolveShortcutFolder follows redirect", folder, MainForm.ResolveShortcutFolder(lnkHop1, true));
        }

        internal static void WriteSyntheticLnk(string outPath, string ansiBase, string ansiSuffix, string uniBase, string uniSuffix, string workingDirUtf16)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                // Header (0x4C bytes)
                byte[] header = new byte[0x4C];
                header[0] = 0x4C; // HeaderSize
                int flags = 0x02; // HasLinkInfo
                if (!string.IsNullOrEmpty(workingDirUtf16)) flags |= 0x10; // HasWorkingDir
                header[0x14] = (byte)(flags & 0xFF);
                header[0x15] = (byte)((flags >> 8) & 0xFF);
                header[0x16] = (byte)((flags >> 16) & 0xFF);
                header[0x17] = (byte)((flags >> 24) & 0xFF);
                bw.Write(header);

                bool hasUni = uniBase != null;
                int liHeaderSize = hasUni ? 0x24 : 0x1C;
                byte[] bAnsiBase = Encoding.Default.GetBytes((ansiBase ?? "") + "\0");
                byte[] bAnsiSuffix = Encoding.Default.GetBytes((ansiSuffix ?? "") + "\0");
                byte[] bUniBase = hasUni ? Encoding.Unicode.GetBytes(uniBase + "\0") : new byte[0];
                byte[] bUniSuffix = hasUni ? Encoding.Unicode.GetBytes((uniSuffix ?? "") + "\0") : new byte[0];

                int offAnsiBase = liHeaderSize;
                int offAnsiSuffix = offAnsiBase + bAnsiBase.Length;
                int offUniBase = offAnsiSuffix + bAnsiSuffix.Length;
                int offUniSuffix = offUniBase + bUniBase.Length;
                int liSize = liHeaderSize + bAnsiBase.Length + bAnsiSuffix.Length + bUniBase.Length + bUniSuffix.Length;

                bw.Write(liSize);
                bw.Write(liHeaderSize);
                bw.Write(1); // VolumeIDAndLocalBasePath
                bw.Write(0); // VolumeIDOffset
                bw.Write(offAnsiBase);
                bw.Write(0); // CommonNetworkRelativeLinkOffset
                bw.Write(offAnsiSuffix);
                if (hasUni)
                {
                    bw.Write(offUniBase);
                    bw.Write(offUniSuffix);
                }
                bw.Write(bAnsiBase);
                bw.Write(bAnsiSuffix);
                if (hasUni)
                {
                    bw.Write(bUniBase);
                    bw.Write(bUniSuffix);
                }
                if (!string.IsNullOrEmpty(workingDirUtf16))
                {
                    bw.Write((ushort)workingDirUtf16.Length);
                    bw.Write(Encoding.Unicode.GetBytes(workingDirUtf16));
                }
                File.WriteAllBytes(outPath, ms.ToArray());
            }
        }

        private static void WriteSyntheticLnkNoLinkInfo(string outPath, string utf16Dir)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                byte[] header = new byte[0x4C];
                header[0] = 0x4C;
                bw.Write(header);
                bw.Write(Encoding.Unicode.GetBytes(utf16Dir + "\0"));
                File.WriteAllBytes(outPath, ms.ToArray());
            }
        }

        private static byte[] BuildScanBuffer(string[] paths)
        {
            using (var ms = new MemoryStream())
            {
                byte[] hdr = new byte[0x14];
                ms.Write(hdr, 0, hdr.Length);
                foreach (string p in paths)
                {
                    byte[] b = Encoding.Unicode.GetBytes(p + "\0");
                    ms.Write(b, 0, b.Length);
                }
                return ms.ToArray();
            }
        }

        // Level 2, step 2.1: search core and highlighting.
        private static void TestSearchCore()
        {
            string savedPair = SearchCore.SearchPair;
            SearchCore.SearchPair = "ru"; // deterministic variants for this group
            try
            {
                // --- 1. Empty query is predictable and never throws ---
                bool threw = false;
                List<string> emptyVariants = null;
                try { emptyVariants = SearchCore.Variants(""); }
                catch { threw = true; }
                Check("Search: Variants(\"\") no throw", !threw, "");
                Check("Search: Variants(\"\") is empty", emptyVariants != null && emptyVariants.Count == 0,
                    "count=" + (emptyVariants == null ? -1 : emptyVariants.Count));

                List<SearchItem> emptyRun = null;
                threw = false;
                try { emptyRun = SearchCore.Run("", MakeSearchSource(new string[] { "notepad", "alpha" }), 10); }
                catch { threw = true; }
                Check("Search: Run(\"\") no throw", !threw, "");
                Check("Search: Run(\"\") returns nothing", emptyRun != null && emptyRun.Count == 0,
                    "count=" + (emptyRun == null ? -1 : emptyRun.Count));

                // --- 2. Layout translation EN <-> RU ---
                CheckEq("Search: Translate ghbdtn->ru", "привет", SearchCore.Translate("ghbdtn", true));
                CheckEq("Search: Translate ru->ghbdtn", "ghbdtn", SearchCore.Translate("привет", false));
                CheckEq("Search: Translate keeps unmapped chars", "123-", SearchCore.Translate("123-", true));
                CheckEq("Search: Translate empty", "", SearchCore.Translate("", true));

                // --- 3. Variants for a bilingual pair ---
                List<string> ruVariants = SearchCore.VariantsForPair("ghbdtn", "ru");
                Check("Search: VariantsForPair ru has cyrillic", ruVariants.Contains("привет"),
                    "count=" + ruVariants.Count);
                Check("Search: VariantsForPair keeps original", ruVariants.Contains("ghbdtn"), "");

                List<string> enVariants = SearchCore.VariantsForPair("привет", "ru");
                Check("Search: VariantsForPair reverse has latin", enVariants.Contains("ghbdtn"),
                    "count=" + enVariants.Count);

                // Score(..., allowLevel) widens fuzzy typo tolerance.
                var fuzzyTarget = new List<string>();
                fuzzyTarget.Add("notepad");
                int sStrict = SearchCore.Score("notepxx", fuzzyTarget, 0);
                int sLoose = SearchCore.Score("notepxx", fuzzyTarget, 3);
                Check("Search: Score allowLevel=0 rejects 2-char typo", sStrict < 0, "s=" + sStrict);
                Check("Search: Score allowLevel=3 accepts 2-char typo", sLoose > 0, "s=" + sLoose);

                // --- 4. ScoreVariant ranking: exact > prefix > substring > none ---
                int sExact = SearchCore.ScoreVariant("notepad", "notepad");   // 1000 - 7
                int sPrefix = SearchCore.ScoreVariant("notepad2", "notepad"); // 1000 - 8
                int sSub = SearchCore.ScoreVariant("notepad2", "pad");        // 700 - 4*2 - 8
                int sNone = SearchCore.ScoreVariant("notepad2", "zzz");       // fuzzy miss
                Check("Search: exact score > prefix", sExact > sPrefix, sExact + " vs " + sPrefix);
                Check("Search: prefix score > substring", sPrefix > sSub, sPrefix + " vs " + sSub);
                Check("Search: substring score > miss", sSub > sNone, sSub + " vs " + sNone);
                Check("Search: miss is negative", sNone < 0, "s=" + sNone);
                Check("Search: word-boundary beats mid-word",
                    SearchCore.ScoreVariant("notepad file", "file") > SearchCore.ScoreVariant("profile", "file"),
                    SearchCore.ScoreVariant("notepad file", "file") + " vs " + SearchCore.ScoreVariant("profile", "file"));

                // Score() over a variant list picks the best variant.
                List<string> mix = new List<string>();
                mix.Add("zzz");
                mix.Add("note");
                int sMix = SearchCore.Score("notepad", mix);
                Check("Search: Score picks best variant", sMix == SearchCore.Score("notepad", new List<string>() { "note" }),
                    "s=" + sMix);
                CheckEq("Search: Score null-safe", "-1", SearchCore.Score(null, mix).ToString());
                CheckEq("Search: Score empty text", "-1", SearchCore.Score("", mix).ToString());

                // --- 5. Run honors the limit and ranks relevant items first ---
                List<SearchItem> src = MakeSearchSource(new string[] { "zzz junk", "tool dddd", "tool a", "tool bb", "tool ccc" });
                List<SearchItem> top = SearchCore.Run("tool", src, 3);
                Check("Search: Run respects limit", top.Count == 3, "count=" + top.Count);
                Check("Search: Run ranks strongest first",
                    top.Count == 3 && top[0].Name == "tool a" && top[1].Name == "tool bb" && top[2].Name == "tool ccc",
                    top.Count > 0 ? top[0].Name : "<empty>");
                Check("Search: Run drops non-matching item", FindByName(top, "zzz junk") == null, "");
                CheckEq("Search: Run null source", "0", SearchCore.Run("tool", null, 5).Count.ToString());

                // --- 6. UiText.FindHighlight positions ---
                int hStart, hLen;
                bool hit = UiText.FindHighlight("notepad++ editor", MakeList("editor"), out hStart, out hLen);
                Check("Search: FindHighlight hits", hit, "");
                CheckEq("Search: FindHighlight start", "10", hStart.ToString());
                CheckEq("Search: FindHighlight len", "6", hLen.ToString());

                hit = UiText.FindHighlight("файл привет мир", MakeList("привет"), out hStart, out hLen);
                Check("Search: FindHighlight cyrillic hits", hit, "");
                CheckEq("Search: FindHighlight cyrillic start", "5", hStart.ToString());
                CheckEq("Search: FindHighlight cyrillic len", "6", hLen.ToString());

                hit = UiText.FindHighlight("aab", MakeList("aa", "a"), out hStart, out hLen);
                Check("Search: FindHighlight earliest+longest wins",
                    hit && hStart == 0 && hLen == 2, "start=" + hStart + " len=" + hLen);

                hit = UiText.FindHighlight("nothing here", MakeList("zzz"), out hStart, out hLen);
                Check("Search: FindHighlight miss returns false", !hit && hStart == -1 && hLen == 0,
                    "hit=" + hit + " start=" + hStart + " len=" + hLen);
                hit = UiText.FindHighlight(null, MakeList("a"), out hStart, out hLen);
                Check("Search: FindHighlight null text safe", !hit, "");
                hit = UiText.FindHighlight("abc", null, out hStart, out hLen);
                Check("Search: FindHighlight null variants safe", !hit, "");

                // --- 7. Special characters never throw ---
                threw = false;
                try
                {
                    SearchCore.Variants("[]*?\\");
                    SearchCore.VariantsForPair("[]*?\\", "ru");
                    SearchCore.ScoreVariant("a[b]*?\\c", "[]*?\\");
                    ulong dummyA, dummyB;
                    SearchCore.MakeMask("[]*?\\", out dummyA, out dummyB);
                    SearchCore.MissingBits(dummyA, dummyA, dummyB, dummyB);
                    UiText.FindHighlight("a[]*?\\b", MakeList("[]*?\\"), out hStart, out hLen);
                }
                catch { threw = true; }
                Check("Search: special chars never throw", !threw, "");

                // --- PairLabel ---
                CheckEq("Search: PairLabel ru", "RU-EN", SearchCore.PairLabel("ru"));
                CheckEq("Search: PairLabel en", "EN", SearchCore.PairLabel("en"));
                CheckEq("Search: PairLabel empty", "EN", SearchCore.PairLabel(""));
                CheckEq("Search: PairLabel uppercases", "DE-EN", SearchCore.PairLabel("DE"));

                // --- MakeMask / MissingBits ---
                ulong maskA, maskB;
                SearchCore.MakeMask("abc", out maskA, out maskB);
                Check("Search: MakeMask letters", maskA != 0 && maskB == 0, "a=" + maskA + " b=" + maskB);
                CheckEq("Search: MissingBits full overlap", "0",
                    SearchCore.MissingBits(maskA, maskA, maskB, maskB).ToString());
                SearchCore.MakeMask("xyz", out maskA, out maskB);
                CheckEq("Search: MissingBits counts", "3",
                    SearchCore.MissingBits(maskA, 0, 0, 0).ToString());
            }
            finally
            {
                SearchCore.SearchPair = savedPair;
            }
        }

        private static SearchItem MakeSearchItem(string name)
        {
            SearchItem it = new SearchItem();
            it.Name = name;
            it.NameLower = name.ToLowerInvariant();
            it.FullPath = name;
            it.Dir = "";
            SearchCore.MakeMask(it.NameLower, out it.MaskA, out it.MaskB);
            return it;
        }

        private static List<SearchItem> MakeSearchSource(string[] names)
        {
            var list = new List<SearchItem>();
            foreach (string n in names) list.Add(MakeSearchItem(n));
            return list;
        }

        private static SearchItem FindByName(List<SearchItem> list, string name)
        {
            foreach (SearchItem it in list)
                if (it.Name == name) return it;
            return null;
        }

        private static List<string> MakeList(params string[] values)
        {
            return new List<string>(values);
        }

        // Level 2, step 2.2: records.xml save/load round trip and corruption handling.
        private static void TestRecordsRoundTrip()
        {
            string path = Path.Combine(tempDir, "records.xml");

            Records r = new Records();
            TabData tab1 = new TabData();
            tab1.Name = "Рабочий стол";
            tab1.IsGridLayout = true;
            ShortcutItem item1 = new ShortcutItem();
            item1.Name = "Блокнот";
            item1.Path = @"C:\Windows\notepad.exe";
            item1.GridX = 2;
            item1.GridY = 3;
            item1.Size = 2;
            item1.ShortDescription = "заметки";
            ShortcutItem item2 = new ShortcutItem();
            item2.Name = "Проводник";
            item2.Path = @"C:\Windows\explorer.exe";
            item2.GridX = -1;
            item2.GridY = -1;
            item2.Size = 4;
            item2.IsFolder = true;
            tab1.Items.Add(item1);
            tab1.Items.Add(item2);

            TabData tab2 = new TabData();
            tab2.Name = "Игры";
            tab2.IsGridLayout = false;
            tab2.Kind = "startmenu";
            ShortcutItem item3 = new ShortcutItem();
            item3.Name = "Калькулятор";
            item3.Path = "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
            item3.IsUwp = true;
            tab2.Items.Add(item3);

            r.Tabs.Add(tab1);
            r.Tabs.Add(tab2);

            TileGroup grp = new TileGroup();
            grp.Name = "Работа";
            grp.X = 1;
            grp.Y = 2;
            grp.W = 4;
            grp.H = 2;
            tab1.EnsureGroups().Add(grp);

            r.Save(path);
            Check("Records: Save writes file", File.Exists(path), path);

            Records back = Records.Load(path);
            bool twoTabs = back != null && back.Tabs.Count == 2;
            Check("Records: Load returns 2 tabs", twoTabs,
                "count=" + (back == null ? -1 : back.Tabs.Count));
            if (twoTabs)
            {
            CheckEq("Records: tab1 name", "Рабочий стол", back.Tabs[0].Name);
            Check("Records: tab1 layout flag", back.Tabs[0].IsGridLayout, "");
            CheckEq("Records: tab2 name", "Игры", back.Tabs[1].Name);
            CheckEq("Records: tab2 kind", "startmenu", back.Tabs[1].Kind);
            Check("Records: tab2 free layout", !back.Tabs[1].IsGridLayout, "");

            Check("Records: item count preserved", back.Tabs[0].Items.Count == 2,
                "count=" + back.Tabs[0].Items.Count);
            Check("Records: tab2 item count preserved", back.Tabs[1].Items.Count == 1,
                "count=" + back.Tabs[1].Items.Count);
            if (back.Tabs[0].Items.Count == 2 && back.Tabs[1].Items.Count == 1)
            {
            CheckEq("Records: cyrillic name preserved", "Блокнот", back.Tabs[0].Items[0].Name);
            CheckEq("Records: path preserved", @"C:\Windows\notepad.exe", back.Tabs[0].Items[0].Path);
            CheckEq("Records: GridX preserved", "2", back.Tabs[0].Items[0].GridX.ToString());
            CheckEq("Records: GridY preserved", "3", back.Tabs[0].Items[0].GridY.ToString());
            CheckEq("Records: Size preserved", "2", back.Tabs[0].Items[0].Size.ToString());
            CheckEq("Records: description preserved", "заметки", back.Tabs[0].Items[0].ShortDescription);
            CheckEq("Records: default Size", "2", new ShortcutItem().Size.ToString());
            CheckEq("Records: default GridX", "-1", new ShortcutItem().GridX.ToString());

            CheckEq("Records: uwp item name", "Калькулятор", back.Tabs[1].Items[0].Name);
            Check("Records: uwp flag preserved", back.Tabs[1].Items[0].IsUwp, "");
            Check("Records: folder flag preserved", back.Tabs[0].Items[1].IsFolder, "");
            }
            else
            {
                Check("Records: item details skipped", false,
                    "tab1=" + back.Tabs[0].Items.Count + " tab2=" + back.Tabs[1].Items.Count);
            }

            List<TileGroup> groups = back.Tabs[0].EnsureGroups();
            Check("Records: group count", groups.Count == 1, "count=" + groups.Count);
            if (groups.Count == 1)
            {
            CheckEq("Records: group name", "Работа", groups[0].Name);
            CheckEq("Records: group rect", "1,2,4,2",
                groups[0].X + "," + groups[0].Y + "," + groups[0].W + "," + groups[0].H);
            }
            else
            {
                Check("Records: group details skipped", false, "count=" + groups.Count);
            }
            }
            else
            {
                Check("Records: round-trip details skipped", false,
                    "tab count is " + (back == null ? "null" : back.Tabs.Count.ToString()));
            }

            // EnsureGroups: lazily creates the list and is idempotent.
            TabData fresh = new TabData();
            fresh.Groups = null;
            List<TileGroup> g1 = fresh.EnsureGroups();
            Check("Records: EnsureGroups creates list", g1 != null && g1.Count == 0, "");
            Check("Records: EnsureGroups idempotent", object.ReferenceEquals(g1, fresh.EnsureGroups()), "");

            // Missing file: defaults, no DataGuard side effects.
            string missing = Path.Combine(tempDir, "no_such_records.xml");
            Records def = Records.Load(missing);
            Check("Records: missing file gives defaults",
                def != null && def.Tabs.Count == 1 && def.Tabs[0].Name == "Main",
                def == null ? "null" : def.Tabs.Count + "/" + RecordTabName(def));

            // Corrupt file: no crash, defaults returned, damaged copy kept aside.
            string broken = Path.Combine(tempDir, "broken_records.xml");
            File.WriteAllText(broken, "<bad");
            Records fromBroken = null;
            bool threw = false;
            try { fromBroken = Records.Load(broken); }
            catch { threw = true; }
            Check("Records: broken xml no throw", !threw, "");
            Check("Records: broken xml gives defaults",
                fromBroken != null && fromBroken.Tabs.Count == 1 && fromBroken.Tabs[0].Name == "Main",
                fromBroken == null ? "null" : fromBroken.Tabs.Count + "/" + RecordTabName(fromBroken));
            Check("Records: broken file moved aside", !File.Exists(broken), broken);
            string[] aside = Directory.GetFiles(tempDir, "broken_records.xml.broken-*");
            Check("Records: exactly one damaged copy", aside.Length == 1, "count=" + aside.Length);
            Check("Records: damaged copy keeps content",
                aside.Length == 1 && File.ReadAllText(aside[0]) == "<bad",
                aside.Length == 1 ? File.ReadAllText(aside[0]) : "");
        }

        private static string RecordTabName(Records r)
        {
            if (r == null || r.Tabs == null || r.Tabs.Count == 0) return "<none>";
            return r.Tabs[0].Name;
        }

        // Level 2, step 2.3: ZipWriter/ZipReader round trip and backup validation.
        private static void TestZipRoundTrip()
        {
            string aPath = Path.Combine(tempDir, "a.txt");
            string bPath = Path.Combine(tempDir, "b.txt");
            string subDir = Path.Combine(tempDir, "sub");
            Directory.CreateDirectory(subDir);
            string cPath = Path.Combine(subDir, "c.txt");

            File.WriteAllText(aPath, "hello world", Encoding.ASCII);
            File.WriteAllBytes(bPath, Encoding.UTF8.GetBytes("привет мир, Tilettes!"));
            File.WriteAllText(cPath, "nested content 12345", Encoding.UTF8);

            string zipPath = Path.Combine(tempDir, "backup.zip");
            var pairs = new List<KeyValuePair<string, string>>();
            pairs.Add(new KeyValuePair<string, string>("a.txt", aPath));
            pairs.Add(new KeyValuePair<string, string>("b.txt", bPath));
            pairs.Add(new KeyValuePair<string, string>("sub/c.txt", cPath));
            // Missing source must be skipped, not fail the archive.
            pairs.Add(new KeyValuePair<string, string>("gone.txt", Path.Combine(tempDir, "no_such_file.txt")));

            bool created = ZipWriter.Create(zipPath, pairs);
            Check("Zip: Create returns true", created, "");
            Check("Zip: archive exists", File.Exists(zipPath), zipPath);

            List<ZipReader.Entry> entries = ZipReader.List(zipPath);
            Check("Zip: entry count (missing source skipped)", entries.Count == 3,
                "count=" + entries.Count);
            Check("Zip: entry names use forward slashes",
                ContainsEntry(entries, "a.txt") && ContainsEntry(entries, "b.txt") &&
                ContainsEntry(entries, "sub/c.txt"),
                EntryNames(entries));
            Check("Zip: no entry for missing source", !ContainsEntry(entries, "gone.txt"), EntryNames(entries));

            // Extract byte-for-byte, including the cyrillic file and the nested folder.
            string outDir = Path.Combine(tempDir, "out");
            ExtractAndCompare(zipPath, entries, "a.txt", aPath, outDir);
            ExtractAndCompare(zipPath, entries, "b.txt", bPath, outDir);
            ExtractAndCompare(zipPath, entries, "sub/c.txt", cPath, outDir);
            Check("Zip: nested extract lands in subfolder",
                File.Exists(Path.Combine(outDir, "sub", "c.txt")), outDir);

            // Sizes reported by the central directory match the sources.
            Check("Zip: reported size of ascii entry", EntrySize(entries, "a.txt") == 11,
                "size=" + EntrySize(entries, "a.txt"));
            Check("Zip: reported size of unicode entry",
                EntrySize(entries, "b.txt") == Encoding.UTF8.GetByteCount("привет мир, Tilettes!"),
                "size=" + EntrySize(entries, "b.txt"));

            // CRC32 of the standard check vector "123456789" is 0xCBF43926.
            CheckEq("Zip: Crc32 check vector", "CBF43926",
                ZipWriter.Crc32(Encoding.ASCII.GetBytes("123456789"), 9).ToString("X8"));
            CheckEq("Zip: Crc32 empty", "00000000",
                ZipWriter.Crc32(new byte[0], 0).ToString("X8"));

            // EOCD detection on a real archive and on garbage.
            byte[] zipBytes = File.ReadAllBytes(zipPath);
            Check("Zip: FindEocd locates real archive", ZipReader.FindEocd(zipBytes) >= 0,
                "pos=" + ZipReader.FindEocd(zipBytes));
            byte[] garbage = Encoding.ASCII.GetBytes("this is definitely not a zip file at all");
            CheckEq("Zip: FindEocd rejects garbage", "-1", ZipReader.FindEocd(garbage).ToString());

            // Garbage archive: List signals an error instead of hanging or crashing.
            string garbageZip = Path.Combine(tempDir, "garbage.zip");
            File.WriteAllBytes(garbageZip, garbage);
            bool threw = false;
            string msg = "";
            try { ZipReader.List(garbageZip); }
            catch (Exception ex) { threw = true; msg = ex.GetType().Name; }
            Check("Zip: List rejects garbage archive", threw, msg);

            // Truncated archive: same, promptly.
            string truncated = Path.Combine(tempDir, "truncated.zip");
            byte[] cut = new byte[zipBytes.Length / 2];
            Array.Copy(zipBytes, cut, cut.Length);
            File.WriteAllBytes(truncated, cut);
            threw = false; msg = "";
            try { ZipReader.List(truncated); }
            catch (Exception ex) { threw = true; msg = ex.GetType().Name; }
            Check("Zip: List rejects truncated archive", threw, msg);

            // Corrupting the local header signature must fail the extract with an
            // error (the central directory is still readable, so List succeeds).
            string badHeader = Path.Combine(tempDir, "badheader.zip");
            byte[] damaged = (byte[])zipBytes.Clone();
            damaged[0] = 0x00;
            File.WriteAllBytes(badHeader, damaged);
            List<ZipReader.Entry> damagedEntries = ZipReader.List(badHeader);
            Check("Zip: List survives damaged local header", damagedEntries.Count == 3,
                "count=" + damagedEntries.Count);
            threw = false; msg = "";
            try { ZipReader.Extract(badHeader, damagedEntries[0], Path.Combine(tempDir, "never.bin")); }
            catch (Exception ex) { threw = true; msg = ex.GetType().Name; }
            Check("Zip: Extract signals damaged entry", threw, msg);
            Check("Zip: Extract wrote nothing on failure", !File.Exists(Path.Combine(tempDir, "never.bin")), "");

            // ValidateBackupZip: a real Tilettes backup passes, others are rejected.
            // Use a dedicated file so this group never depends on TestRecordsRoundTrip.
            string ownRecords = Path.Combine(tempDir, "zip_records.xml");
            File.WriteAllText(ownRecords, "<records/>", Encoding.UTF8);
            string goodZip = Path.Combine(tempDir, "good_backup.zip");
            var backupPairs = new List<KeyValuePair<string, string>>();
            backupPairs.Add(new KeyValuePair<string, string>("records.xml", ownRecords));
            Check("Zip: Create backup archive", ZipWriter.Create(goodZip, backupPairs), goodZip);
            string okReason = BackupManager.ValidateBackupZip(goodZip);
            Check("Zip: ValidateBackupZip accepts records.xml", okReason == null, okReason ?? "null");

            string settingsZip = Path.Combine(tempDir, "settings_backup.zip");
            var settingsPairs = new List<KeyValuePair<string, string>>();
            settingsPairs.Add(new KeyValuePair<string, string>("settings.ini", aPath));
            Check("Zip: Create settings archive", ZipWriter.Create(settingsZip, settingsPairs), settingsZip);
            okReason = BackupManager.ValidateBackupZip(settingsZip);
            Check("Zip: ValidateBackupZip accepts settings.ini", okReason == null, okReason ?? "null");

            string foreignZip = Path.Combine(tempDir, "foreign.zip");
            var foreignPairs = new List<KeyValuePair<string, string>>();
            foreignPairs.Add(new KeyValuePair<string, string>("readme.txt", aPath));
            Check("Zip: Create foreign archive", ZipWriter.Create(foreignZip, foreignPairs), foreignZip);
            string reject = BackupManager.ValidateBackupZip(foreignZip);
            Check("Zip: ValidateBackupZip rejects foreign archive",
                reject != null && reject.Length > 0, reject ?? "null");

            reject = BackupManager.ValidateBackupZip(garbageZip);
            Check("Zip: ValidateBackupZip rejects unreadable archive",
                reject != null && reject.Length > 0, reject ?? "null");

            reject = BackupManager.ValidateBackupZip(Path.Combine(tempDir, "missing.zip"));
            Check("Zip: ValidateBackupZip handles missing file",
                reject != null && reject.Length > 0, reject ?? "null");
        }

        private static bool ContainsEntry(List<ZipReader.Entry> entries, string name)
        {
            foreach (ZipReader.Entry e in entries)
                if (e.Name == name) return true;
            return false;
        }

        private static long EntrySize(List<ZipReader.Entry> entries, string name)
        {
            foreach (ZipReader.Entry e in entries)
                if (e.Name == name) return e.Size;
            return -1;
        }

        private static string EntryNames(List<ZipReader.Entry> entries)
        {
            var sb = new StringBuilder();
            foreach (ZipReader.Entry e in entries)
            {
                if (sb.Length > 0) sb.Append(",");
                sb.Append(e.Name);
            }
            return sb.ToString();
        }

        private static void ExtractAndCompare(string zipPath, List<ZipReader.Entry> entries,
            string name, string sourcePath, string outDir)
        {
            ZipReader.Entry target = null;
            foreach (ZipReader.Entry e in entries)
                if (e.Name == name) { target = e; break; }
            if (target == null)
            {
                Check("Zip: extract " + name, false, "entry not found");
                return;
            }
            string dest = Path.Combine(outDir, name.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                ZipReader.Extract(zipPath, target, dest);
            }
            catch (Exception ex)
            {
                Check("Zip: extract " + name, false, ex.GetType().Name + ": " + ex.Message);
                return;
            }
            byte[] expected = File.ReadAllBytes(sourcePath);
            byte[] actual = File.ReadAllBytes(dest);
            Check("Zip: extracted bytes match " + name, BytesEqual(expected, actual),
                "expected=" + expected.Length + " actual=" + actual.Length);
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Level 2, step 2.4: DataGuard sets damaged files aside and reports failure.
        // DataGuard.FlushPending is deliberately NOT called (it shows UI).
        private static void TestDataGuard()
        {
            string path = Path.Combine(tempDir, "broken.xml");
            File.WriteAllText(path, "corrupt", Encoding.UTF8);

            bool result = true;
            bool threw = false;
            try
            {
                result = DataGuard.OnReadFailure(path, "ut", new InvalidOperationException("test"));
            }
            catch { threw = true; }

            Check("DataGuard: no throw", !threw, "");
            Check("DataGuard: returns false", !result, "result=" + result);
            Check("DataGuard: original moved aside", !File.Exists(path), path);

            string[] aside = Directory.GetFiles(tempDir, "broken.xml.broken-*");
            Check("DataGuard: exactly one damaged copy", aside.Length == 1, "count=" + aside.Length);
            Check("DataGuard: damaged copy keeps content",
                aside.Length == 1 && File.ReadAllText(aside[0]) == "corrupt",
                aside.Length == 1 ? File.ReadAllText(aside[0]) : "");

            // Missing file: still false, no copy is invented.
            string missing = Path.Combine(tempDir, "no_such.xml");
            result = true;
            threw = false;
            try { result = DataGuard.OnReadFailure(missing, "ut", new InvalidOperationException("test")); }
            catch { threw = true; }
            Check("DataGuard: missing file no throw", !threw, "");
            Check("DataGuard: missing file returns false", !result, "result=" + result);
            Check("DataGuard: no copy for missing file",
                Directory.GetFiles(tempDir, "no_such.xml.broken-*").Length == 0, "");

            // Null/empty path and null exception must not crash either.
            bool nullRes = true, emptyRes = true;
            threw = false;
            try
            {
                nullRes = DataGuard.OnReadFailure(null, "ut", null);
                emptyRes = DataGuard.OnReadFailure("", "ut", null);
            }
            catch { threw = true; }
            Check("DataGuard: null/empty path and exception safe", !threw, "");
            Check("DataGuard: null path returns false", !nullRes, "result=" + nullRes);
            Check("DataGuard: empty path returns false", !emptyRes, "result=" + emptyRes);
        }

        // Level 2, step 2.5: settings.ini save/load round trip, legacy and
        // corrupted keys, and the first-start fit on a small work area.
        private static void TestSettingsRoundTrip()
        {
            // --- 1. Round trip with non-default values ---
            Settings s = new Settings();
            s.StartupWidth = 1234;
            s.StartupHeight = 777;
            s.WindowX = 10;
            s.WindowY = 20;
            s.HotkeyShow = "Ctrl+Alt+J";
            s.GridColumns = 20;
            s.GridRows = 12;
            s.Language = "de";
            s.SearchLangPair = "en";
            s.FolderConsolePreset = "cmd";
            s.FolderConsole = @"C:\Windows\System32\cmd.exe";
            s.FolderOpenPreset = "notepad";
            s.FolderOpenProgram = @"C:\tools\x.exe";
            s.ActiveTab = "Games";
            s.ShowTabName = "Tab!";
            s.TrayIconAlways = false;
            s.EditMode = false;
            s.SearchFuzzyLevel = 1;
            s.FontItemsName = "Arial";
            s.FontItemsSize = 18;
            s.LastBackupDate = "2026-01-02";

            string path = Path.Combine(tempDir, "settings.ini");
            s.Save(path);
            Check("Settings: Save writes file", File.Exists(path), path);

            Settings back = Settings.Load(path);
            Check("Settings: round trip StartupWidth", back.StartupWidth == 1234,
                "w=" + back.StartupWidth);
            Check("Settings: round trip StartupHeight", back.StartupHeight == 777,
                "h=" + back.StartupHeight);
            Check("Settings: round trip WindowX", back.WindowX == 10, "x=" + back.WindowX);
            Check("Settings: round trip WindowY", back.WindowY == 20, "y=" + back.WindowY);
            CheckEq("Settings: round trip HotkeyShow", "Ctrl+Alt+J", back.HotkeyShow);
            Check("Settings: round trip GridColumns", back.GridColumns == 20,
                "cols=" + back.GridColumns);
            Check("Settings: round trip GridRows", back.GridRows == 12,
                "rows=" + back.GridRows);
            CheckEq("Settings: round trip Language", "de", back.Language);
            CheckEq("Settings: round trip SearchLangPair", "en", back.SearchLangPair);
            CheckEq("Settings: round trip FolderConsolePreset", "cmd", back.FolderConsolePreset);
            CheckEq("Settings: round trip FolderConsole", @"C:\Windows\System32\cmd.exe",
                back.FolderConsole);
            CheckEq("Settings: round trip FolderOpenPreset", "notepad", back.FolderOpenPreset);
            CheckEq("Settings: round trip FolderOpenProgram", @"C:\tools\x.exe",
                back.FolderOpenProgram);
            CheckEq("Settings: round trip ActiveTab", "Games", back.ActiveTab);
            CheckEq("Settings: round trip ShowTabName", "Tab!", back.ShowTabName);
            Check("Settings: round trip TrayIconAlways", !back.TrayIconAlways, "");
            Check("Settings: round trip EditMode", !back.EditMode, "");
            Check("Settings: round trip SearchFuzzyLevel", back.SearchFuzzyLevel == 1,
                "level=" + back.SearchFuzzyLevel);
            CheckEq("Settings: round trip FontItemsName", "Arial", back.FontItemsName);
            Check("Settings: round trip FontItemsSize", back.FontItemsSize == 18,
                "size=" + back.FontItemsSize);
            CheckEq("Settings: round trip LastBackupDate", "2026-01-02", back.LastBackupDate);

            // --- 2. Missing file: factory defaults ---
            Settings def = Settings.Load(Path.Combine(tempDir, "no_such_settings.ini"));
            Check("Settings: missing file default width", def.StartupWidth == 900,
                "w=" + def.StartupWidth);
            CheckEq("Settings: missing file default language", "ru", def.Language);
            Check("Settings: missing file default grid", def.GridColumns == 16 && def.GridRows == 16,
                "cols=" + def.GridColumns + " rows=" + def.GridRows);

            // --- 3. Legacy ini without the newer keys ---
            string legacy = Path.Combine(tempDir, "legacy.ini");
            File.WriteAllLines(legacy, new string[]
            {
                "[Settings]",
                "HotkeyShow=Ctrl+J",
                "StartupWidth=640",
                "HotkeyWin=true",
                "Language=fr"
            });
            Settings old = Settings.Load(legacy);
            Check("Settings: legacy keeps known key", old.HotkeyShow == "Ctrl+J",
                "hk=" + old.HotkeyShow);
            Check("Settings: legacy width applied", old.StartupWidth == 640,
                "w=" + old.StartupWidth);
            Check("Settings: legacy keeps default height", old.StartupHeight == 800,
                "h=" + old.StartupHeight);
            Check("Settings: legacy keeps default grid", old.GridColumns == 16,
                "cols=" + old.GridColumns);
            // Missing FolderConsolePreset/FolderOpenPreset keys stay at defaults.
            Check("Settings: legacy folder presets default",
                old.FolderConsolePreset == "" && old.FolderOpenPreset == "",
                "'" + old.FolderConsolePreset + "'/'" + old.FolderOpenPreset + "'");
            // v0.6.6 migration: no HotkeyStartClick key + HotkeyWin=true -> true.
            Check("Settings: legacy HotkeyStartClick follows HotkeyWin",
                old.HotkeyStartClick, "value=" + old.HotkeyStartClick);
            CheckEq("Settings: legacy Language applied", "fr", old.Language);
            // Unknown SearchLangPair falls back to the language.
            CheckEq("Settings: legacy SearchLangPair falls back", "fr", old.SearchLangPair);

            // --- 4. Corrupted int/bool values fall back to safe defaults ---
            string broken = Path.Combine(tempDir, "broken.ini");
            File.WriteAllLines(broken, new string[]
            {
                "[Settings]",
                "StartupWidth=abc",
                "AutoStart=maybe",
                "EditModeState=7",
                "AuraTransparency=250",
                "BackupDays=999",
                "LabelAlign2Rows=5",
                "Language=xx",
                "SearchLangPair=yy",
                "GridExtraRows=-5"
            });
            Settings heal = null;
            bool threw = false;
            try { heal = Settings.Load(broken); }
            catch { threw = true; }
            Check("Settings: corrupted ini no throw", !threw, "");
            if (!threw && heal != null)
            {
                Check("Settings: bad int keeps default width", heal.StartupWidth == 900,
                    "w=" + heal.StartupWidth);
                Check("Settings: bad bool keeps default AutoStart", !heal.AutoStart, "");
                Check("Settings: out-of-range EditModeState keeps default",
                    heal.EditModeState == 1, "state=" + heal.EditModeState);
                Check("Settings: AuraTransparency clamped to 100",
                    heal.AuraTransparency == 100, "v=" + heal.AuraTransparency);
                Check("Settings: BackupDays clamped to 365",
                    heal.BackupDays == 365, "v=" + heal.BackupDays);
                Check("Settings: GridExtraRows clamped to 0",
                    heal.GridExtraRows == 0, "v=" + heal.GridExtraRows);
                Check("Settings: out-of-range LabelAlign2Rows keeps default",
                    heal.LabelAlign2Rows == 1, "v=" + heal.LabelAlign2Rows);
                CheckEq("Settings: unsupported Language keeps default", "ru", heal.Language);
                CheckEq("Settings: unsupported SearchLangPair follows language", "ru",
                    heal.SearchLangPair);
            }
            else
            {
                Check("Settings: corrupted ini details skipped", false,
                    heal == null ? "null" : "unexpected success path");
            }

            // --- 5. FitFirstStartToScreen on a small work area ---
            Settings fit = new Settings(); // factory 900x800 at (100,100), 16x16 grid
            Settings.FitFirstStartToScreen(fit, new System.Drawing.Rectangle(0, 0, 800, 600));
            Check("Settings: fit keeps aspect inside work area",
                fit.WindowY + fit.StartupHeight <= 600 - 24,
                "y=" + fit.WindowY + " h=" + fit.StartupHeight);
            Check("Settings: fit keeps window inside horizontally",
                fit.WindowX + fit.StartupWidth <= 800 - 8,
                "x=" + fit.WindowX + " w=" + fit.StartupWidth);
            Check("Settings: fit shrinks the factory size",
                fit.StartupWidth < 900 && fit.StartupHeight < 800,
                "w=" + fit.StartupWidth + " h=" + fit.StartupHeight);
            Check("Settings: fit keeps minimum size",
                fit.StartupWidth >= 700 && fit.StartupHeight >= 560,
                "w=" + fit.StartupWidth + " h=" + fit.StartupHeight);
            Check("Settings: fit trims grid rows and columns",
                fit.GridRows < 16 && fit.GridColumns < 16,
                "rows=" + fit.GridRows + " cols=" + fit.GridColumns);
            Check("Settings: fit keeps grid at least 10x10",
                fit.GridRows >= 10 && fit.GridColumns >= 10,
                "rows=" + fit.GridRows + " cols=" + fit.GridColumns);

            // A big work area leaves the factory size alone.
            Settings big = new Settings();
            Settings.FitFirstStartToScreen(big, new System.Drawing.Rectangle(0, 0, 1920, 1080));
            Check("Settings: fit no-op on big screen",
                big.StartupWidth == 900 && big.StartupHeight == 800 &&
                big.WindowX == 100 && big.WindowY == 100 &&
                big.GridRows == 16 && big.GridColumns == 16,
                "w=" + big.StartupWidth + " h=" + big.StartupHeight);

            // A degenerate work area must not throw or resize anything.
            Settings zero = new Settings();
            bool fitThrew = false;
            try { Settings.FitFirstStartToScreen(zero, new System.Drawing.Rectangle(0, 0, 0, 0)); }
            catch { fitThrew = true; }
            Check("Settings: fit degenerate area safe", !fitThrew &&
                zero.StartupWidth == 900 && zero.StartupHeight == 800,
                "w=" + zero.StartupWidth + " h=" + zero.StartupHeight);

            // A moderate laptop screen: whatever it does, the window must fit.
            Settings laptop = new Settings();
            Settings.FitFirstStartToScreen(laptop, new System.Drawing.Rectangle(0, 0, 1024, 768));
            Check("Settings: fit laptop area contains window",
                laptop.WindowY + laptop.StartupHeight <= 768 - 24 &&
                laptop.WindowX + laptop.StartupWidth <= 1024 - 8,
                "x=" + laptop.WindowX + " y=" + laptop.WindowY +
                " w=" + laptop.StartupWidth + " h=" + laptop.StartupHeight);
        }

        // Level 2, step 2.6: bookmarks store and user file type rules.
        private static void TestBookmarksAndFileTypes()
        {
            // Global FileTypes rules must survive this group untouched.
            List<FileTypeRule> savedRules = FileTypes.CloneRules();
            try
            {
                // ---------- bookmarks ----------
                string bmPath = Path.Combine(tempDir, "bookmarks.xml");

                // Round trip with cyrillic names, a group and a child command.
                var mine = new List<ExplorerBookmark>();
                ExplorerBookmark group = new ExplorerBookmark();
                group.Kind = "group";
                group.Name = "Мои команды";
                ExplorerBookmark cmd = new ExplorerBookmark();
                cmd.Kind = "cmd";
                cmd.Name = "сборка";
                cmd.Value = "build.bat --release";
                group.Children.Add(cmd);
                ExplorerBookmark folder = new ExplorerBookmark();
                folder.Kind = "folder";
                folder.Name = "Загрузки";
                folder.Value = @"C:\Users\me\Downloads";
                mine.Add(group);
                mine.Add(folder);

                BookmarksStore.Save(bmPath, mine);
                Check("Bookmarks: Save writes file", File.Exists(bmPath), bmPath);

                List<ExplorerBookmark> back = BookmarksStore.Load(bmPath);
                Check("Bookmarks: load returns entries", back != null && back.Count >= 2,
                    "count=" + (back == null ? -1 : back.Count));
                if (back != null && back.Count >= 2)
                {
                    CheckEq("Bookmarks: first entry name", "Мои команды", back[0].Name);
                    CheckEq("Bookmarks: first entry kind", "group", back[0].Kind);
                    Check("Bookmarks: child count preserved",
                        back[0].Children != null && back[0].Children.Count == 1,
                        "count=" + (back[0].Children == null ? -1 : back[0].Children.Count));
                    if (back[0].Children != null && back[0].Children.Count == 1)
                    {
                        CheckEq("Bookmarks: child command preserved", "build.bat --release",
                            back[0].Children[0].Value);
                        CheckEq("Bookmarks: child kind", "cmd", back[0].Children[0].Kind);
                    }
                    CheckEq("Bookmarks: folder entry preserved", @"C:\Users\me\Downloads",
                        back[1].Value);
                    // Load() merges the seeded default groups; mine stay first.
                    Check("Bookmarks: default groups merged in", back.Count > 2,
                        "count=" + back.Count);
                }
                else
                {
                    Check("Bookmarks: round trip details skipped", false,
                        "count=" + (back == null ? -1 : back.Count));
                }

                // Missing file: seeded defaults are returned and written to disk.
                string freshPath = Path.Combine(tempDir, "fresh_bookmarks.xml");
                List<ExplorerBookmark> fresh = BookmarksStore.Load(freshPath);
                Check("Bookmarks: missing file seeds defaults",
                    fresh != null && fresh.Count == 3, "count=" + (fresh == null ? -1 : fresh.Count));
                Check("Bookmarks: seeded file created", File.Exists(freshPath), freshPath);
                if (fresh != null && fresh.Count == 3)
                {
                    CheckEq("Bookmarks: first default group", "Docker", fresh[0].Name);
                    CheckEq("Bookmarks: second default group", "CMD", fresh[1].Name);
                    CheckEq("Bookmarks: third default group", "PowerShell", fresh[2].Name);
                }

                // MergeDefaults: empty list gets the groups; a second call does
                // not duplicate anything.
                var empty = new List<ExplorerBookmark>();
                BookmarksStore.MergeDefaults(empty);
                int afterFirst = empty.Count;
                BookmarksStore.MergeDefaults(empty);
                Check("Bookmarks: MergeDefaults fills empty list", afterFirst == 3,
                    "count=" + afterFirst);
                Check("Bookmarks: MergeDefaults idempotent", empty.Count == afterFirst,
                    FirstSecond(afterFirst, empty.Count));

                // Existing group with the same name (case-insensitive) gets only
                // the missing commands appended, not a second group.
                var partial = new List<ExplorerBookmark>();
                ExplorerBookmark existing = new ExplorerBookmark();
                existing.Kind = "group";
                existing.Name = "docker"; // different case
                ExplorerBookmark keep = new ExplorerBookmark();
                keep.Kind = "cmd";
                keep.Name = "my own";
                keep.Value = "my-own-cmd";
                existing.Children.Add(keep);
                partial.Add(existing);
                BookmarksStore.MergeDefaults(partial);
                // The user group stays first; only the missing default groups
                // (CMD, PowerShell) are appended after it.
                Check("Bookmarks: MergeDefaults keeps user command",
                    partial.Count == 3 && partial[0].Name == "docker" &&
                    partial[0].Children != null && partial[0].Children.Count >= 1 &&
                    partial[0].Children[0].Value == "my-own-cmd",
                    "groups=" + partial.Count);
                int dockerChildren = partial[0].Children.Count;
                BookmarksStore.MergeDefaults(partial);
                Check("Bookmarks: MergeDefaults does not duplicate commands",
                    partial[0].Children.Count == dockerChildren,
                    FirstSecond(dockerChildren, partial[0].Children.Count));

                // Null list is a no-op, not a crash.
                bool threw = false;
                try { BookmarksStore.MergeDefaults(null); }
                catch { threw = true; }
                Check("Bookmarks: MergeDefaults null safe", !threw, "");

                // Corrupt XML: empty list back, damaged file set aside by DataGuard.
                string badBm = Path.Combine(tempDir, "bad_bookmarks.xml");
                File.WriteAllText(badBm, "<not-xml", Encoding.UTF8);
                List<ExplorerBookmark> fromBad = null;
                threw = false;
                try { fromBad = BookmarksStore.Load(badBm); }
                catch { threw = true; }
                Check("Bookmarks: corrupt xml no throw", !threw, "");
                Check("Bookmarks: corrupt xml gives empty list",
                    fromBad != null && fromBad.Count == 0,
                    "count=" + (fromBad == null ? -1 : fromBad.Count));
                Check("Bookmarks: corrupt file moved aside", !File.Exists(badBm), badBm);
                Check("Bookmarks: one damaged copy kept",
                    Directory.GetFiles(tempDir, "bad_bookmarks.xml.broken-*").Length == 1, "");

                // Empty file: same recovery path.
                string emptyBm = Path.Combine(tempDir, "empty_bookmarks.xml");
                File.WriteAllText(emptyBm, "", Encoding.UTF8);
                List<ExplorerBookmark> fromEmpty = null;
                threw = false;
                try { fromEmpty = BookmarksStore.Load(emptyBm); }
                catch { threw = true; }
                Check("Bookmarks: empty xml no throw", !threw, "");
                Check("Bookmarks: empty xml gives empty list",
                    fromEmpty != null && fromEmpty.Count == 0,
                    "count=" + (fromEmpty == null ? -1 : fromEmpty.Count));
                Check("Bookmarks: empty file moved aside", !File.Exists(emptyBm), emptyBm);

                // ---------- file type patterns ----------
                List<string> parts = FileTypes.SplitPatterns(".jpg / .jpeg ; .png,.gif");
                Check("FileTypes: SplitPatterns splits all separators",
                    parts.Count == 4 && parts[0] == ".jpg" && parts[3] == ".gif",
                    "count=" + parts.Count);
                CheckEq("FileTypes: SplitPatterns trims", "txt",
                    FileTypes.SplitPatterns("  txt  ")[0]);
                Check("FileTypes: SplitPatterns empty input",
                    FileTypes.SplitPatterns(null).Count == 0 &&
                    FileTypes.SplitPatterns("").Count == 0, "");
                Check("FileTypes: SplitPatterns skips empty segments",
                    FileTypes.SplitPatterns("a//b").Count == 2, "");

                CheckEq("FileTypes: Normalize adds dot", ".txt",
                    FileTypes.NormalizePatternPart("txt"));
                CheckEq("FileTypes: Normalize lowercases", ".txt",
                    FileTypes.NormalizePatternPart(".TXT"));
                CheckEq("FileTypes: star-dot ext becomes plain ext", ".log",
                    FileTypes.NormalizePatternPart("*.log"));
                CheckEq("FileTypes: name mask kept", "readme.*",
                    FileTypes.NormalizePatternPart("readme.*"));
                CheckEq("FileTypes: complex mask kept", "report-*.xlsx",
                    FileTypes.NormalizePatternPart("report-*.xlsx"));
                CheckEq("FileTypes: Normalize rejects dot", "null",
                    FileTypes.NormalizePatternPart(".") == null ? "null" : "value");
                CheckEq("FileTypes: Normalize rejects empty", "null",
                    FileTypes.NormalizePatternPart("") == null ? "null" : "value");
                CheckEq("FileTypes: Normalize rejects path", "null",
                    FileTypes.NormalizePatternPart(@"C:\x") == null ? "null" : "value");
                CheckEq("FileTypes: Normalize rejects drive colon", "null",
                    FileTypes.NormalizePatternPart("a:b") == null ? "null" : "value");

                CheckEq("FileTypes: NormalizeText joins", ".png / .gif",
                    FileTypes.NormalizePatternText(" .png / .gif "));
                CheckEq("FileTypes: NormalizeText dedupes", ".jpg",
                    FileTypes.NormalizePatternText(".JPG / .jpg"));
                CheckEq("FileTypes: NormalizeText one bad part kills it", "null",
                    FileTypes.NormalizePatternText(".txt; C:\\x") == null ? "null" : "value");
                CheckEq("FileTypes: NormalizeText empty", "null",
                    FileTypes.NormalizePatternText("  ") == null ? "null" : "value");

                // ---------- rules: ReplaceAll + GetRuleForPath ----------
                var rules = new List<FileTypeRule>();
                FileTypeRule maskRule = new FileTypeRule();
                maskRule.Extension = "readme.*";
                maskRule.IconPath = "mask.ico";
                FileTypeRule extRule = new FileTypeRule();
                extRule.Extension = ".log";
                extRule.IconPath = "log.ico";
                FileTypeRule jpgRule = new FileTypeRule();
                jpgRule.Extension = ".jpg / .jpeg";
                jpgRule.IconPath = "img.ico";
                FileTypeRule rawRule = new FileTypeRule();
                rawRule.Extension = "txt"; // unnormalized on input
                rawRule.IconPath = "txt.ico";
                rules.Add(maskRule);
                rules.Add(extRule);
                rules.Add(jpgRule);
                rules.Add(rawRule);
                FileTypes.ReplaceAll(rules);

                CheckEq("FileTypes: ReplaceAll normalizes input", ".txt",
                    FileTypes.CloneRules()[3].Extension);
                Check("FileTypes: no rule for unknown path",
                    FileTypes.GetRuleForPath(@"C:\temp\file.unknown") == null, "");
                Check("FileTypes: null path safe",
                    FileTypes.GetRuleForPath(null) == null, "");
                CheckEq("FileTypes: extension rule matches", "log.ico",
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\logs\app.log")));
                CheckEq("FileTypes: extension match is case-insensitive", "log.ico",
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\logs\APP.LOG")));
                CheckEq("FileTypes: grouped patterns both match", "img.ico",
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\pic\photo.jpeg")));
                CheckEq("FileTypes: mask beats extension", "mask.ico",
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\doc\readme.log")));
                Check("FileTypes: mask does not match other names",
                    FileTypes.GetRuleForPath(@"C:\doc\manual.txt") != null &&
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\doc\manual.txt")) == "txt.ico", "");
                Check("FileTypes: .lnk has no configured rule",
                    FileTypes.GetRuleForPath(@"C:\desk\app.lnk") == null, "");
                CheckEq("FileTypes: GetIconForPath matches jpg rule", "img.ico",
                    FileTypes.GetIconForPath(@"C:\pic\a.jpg"));
                Check("FileTypes: GetIconForPath null without rule",
                    FileTypes.GetIconForPath(@"C:\pic\a.xyz") == null, "");

                // CloneRules returns an independent copy.
                List<FileTypeRule> clone = FileTypes.CloneRules();
                Check("FileTypes: CloneRules count", clone.Count == 4, "count=" + clone.Count);
                clone[0].IconPath = "changed.ico";
                CheckEq("FileTypes: CloneRules is deep", "mask.ico",
                    FileTypes.CloneRules()[0].IconPath);

                // ReplaceAll(null) clears the rules; empty input rule is dropped.
                FileTypes.ReplaceAll(null);
                Check("FileTypes: ReplaceAll null clears",
                    FileTypes.CloneRules().Count == 0 &&
                    FileTypes.GetRuleForPath(@"C:\a.log") == null, "");
                var dropped = new List<FileTypeRule>();
                FileTypeRule badRule = new FileTypeRule();
                badRule.Extension = "";
                dropped.Add(badRule);
                FileTypes.ReplaceAll(dropped);
                Check("FileTypes: unusable rule dropped",
                    FileTypes.CloneRules().Count == 0, "");

                // ---------- export / import ----------
                var exportList = new List<FileTypeRule>();
                FileTypeRule e1 = new FileTypeRule();
                e1.Extension = ".md / .markdown";
                e1.IconPath = "md.ico";
                e1.OpenWith = "notepad.exe";
                e1.OpenArgs = "\"%1\"";
                exportList.Add(e1);
                string expPath = Path.Combine(tempDir, "filetypes_export.xml");
                FileTypes.ExportTo(expPath, exportList);
                Check("FileTypes: ExportTo writes file", File.Exists(expPath), expPath);

                List<FileTypeRule> imported = FileTypes.ImportFrom(expPath);
                Check("FileTypes: ImportFrom round trip",
                    imported != null && imported.Count == 1,
                    "count=" + (imported == null ? -1 : imported.Count));
                if (imported != null && imported.Count == 1)
                {
                    CheckEq("FileTypes: imported pattern", ".md / .markdown",
                        imported[0].Extension);
                    CheckEq("FileTypes: imported icon", "md.ico", imported[0].IconPath);
                    CheckEq("FileTypes: imported open-with", "notepad.exe",
                        imported[0].OpenWith);
                    CheckEq("FileTypes: imported args", "\"%1\"", imported[0].OpenArgs);
                }
                else
                {
                    Check("FileTypes: import details skipped", false,
                        "count=" + (imported == null ? -1 : imported.Count));
                }

                Check("FileTypes: ImportFrom missing file", FileTypes.ImportFrom(
                    Path.Combine(tempDir, "no_such_filetypes.xml")) == null, "");
                string badExp = Path.Combine(tempDir, "bad_filetypes.xml");
                File.WriteAllText(badExp, "garbage", Encoding.UTF8);
                Check("FileTypes: ImportFrom corrupt file",
                    FileTypes.ImportFrom(badExp) == null, "");

                // Save/Load of the live rule set into tempDir.
                string livePath = Path.Combine(tempDir, "filetypes.xml");
                var live = new List<FileTypeRule>();
                FileTypeRule liveRule = new FileTypeRule();
                liveRule.Extension = ".ini";
                liveRule.IconPath = "ini.ico";
                live.Add(liveRule);
                FileTypes.ReplaceAll(live);
                FileTypes.Save(livePath);
                Check("FileTypes: Save writes file", File.Exists(livePath), livePath);
                FileTypes.ReplaceAll(null);
                Check("FileTypes: cleared before reload",
                    FileTypes.CloneRules().Count == 0, "");
                FileTypes.Load(livePath);
                CheckEq("FileTypes: Load restores rules", "ini.ico",
                    RuleIcon(FileTypes.GetRuleForPath(@"C:\cfg\app.ini")));
                FileTypes.Load(Path.Combine(tempDir, "no_such_filetypes.xml"));
                Check("FileTypes: Load missing file keeps current rules",
                    FileTypes.CloneRules().Count == 1, "");
            }
            finally
            {
                FileTypes.ReplaceAll(savedRules);
            }
        }

        private static string RuleIcon(FileTypeRule rule)
        {
            return rule == null ? "<null>" : rule.IconPath;
        }

        private static string FirstSecond(int a, int b)
        {
            return "first=" + a + " second=" + b;
        }

        // Level 2, step 2.7: hotkey string parsing and static grid placement.
        private static void TestHotkeyAndGrid()
        {
            // ---------- TryParseHotkey ----------
            Check("Hotkey: Ctrl+Alt+T valid", MainForm.TryParseHotkey("Ctrl+Alt+T"), "");
            Check("Hotkey: Win+Space valid", MainForm.TryParseHotkey("Win+Space"), "");
            Check("Hotkey: Shift+F5 valid", MainForm.TryParseHotkey("Shift+F5"), "");
            Check("Hotkey: Ctrl+Shift+Q valid", MainForm.TryParseHotkey("Ctrl+Shift+Q"), "");
            Check("Hotkey: plain letter valid", MainForm.TryParseHotkey("A"), "");
            Check("Hotkey: lowercase letter valid", MainForm.TryParseHotkey("z"), "");
            Check("Hotkey: digit valid", MainForm.TryParseHotkey("5"), "");
            Check("Hotkey: Space valid", MainForm.TryParseHotkey("Space"), "");
            Check("Hotkey: F1 valid", MainForm.TryParseHotkey("F1"), "");
            Check("Hotkey: F24 valid", MainForm.TryParseHotkey("F24"), "");
            Check("Hotkey: lowercase f10 valid", MainForm.TryParseHotkey("f10"), "");

            Check("Hotkey: empty invalid", !MainForm.TryParseHotkey(""), "");
            Check("Hotkey: whitespace invalid", !MainForm.TryParseHotkey("   "), "");
            Check("Hotkey: None invalid", !MainForm.TryParseHotkey("None"), "");
            Check("Hotkey: none case-insensitive invalid", !MainForm.TryParseHotkey("none"), "");
            Check("Hotkey: null invalid", !MainForm.TryParseHotkey(null), "");
            Check("Hotkey: dangling modifier invalid", !MainForm.TryParseHotkey("Ctrl+"), "");
            Check("Hotkey: lone plus invalid", !MainForm.TryParseHotkey("+"), "");
            Check("Hotkey: junk invalid", !MainForm.TryParseHotkey("NotAKey"), "");
            Check("Hotkey: F0 invalid", !MainForm.TryParseHotkey("F0"), "");
            Check("Hotkey: F25 invalid", !MainForm.TryParseHotkey("F25"), "");
            Check("Hotkey: modifier only invalid", !MainForm.TryParseHotkey("Ctrl+Alt"), "");
            Check("Hotkey: unknown segment ignored when key is valid",
                MainForm.TryParseHotkey("T+NotAKey"), "");

            // ---------- PlaceIntoGridStatic ----------
            // First item lands in the top-left cell.
            var items = new List<ShortcutItem>();
            ShortcutItem first = NewGridItem("first", 1, -1, -1);
            MainForm.PlaceIntoGridStatic(items, first, 4, 3);
            CheckEq("Grid: first item at 0,0", "0,0", first.GridX + "," + first.GridY);

            // A 2x2 block at the origin pushes the next 1x1 item to (2,0).
            items = new List<ShortcutItem>();
            ShortcutItem block = NewGridItem("block", 2, 0, 0);
            items.Add(block);
            ShortcutItem second = NewGridItem("second", 1, -1, -1);
            MainForm.PlaceIntoGridStatic(items, second, 4, 4);
            CheckEq("Grid: 1x1 skips the block", "2,0", second.GridX + "," + second.GridY);

            // A 2x2 item fits into the free space right of a 1x1 at (0,0).
            items = new List<ShortcutItem>();
            items.Add(NewGridItem("tiny", 1, 0, 0));
            ShortcutItem pair = NewGridItem("pair", 2, -1, -1);
            MainForm.PlaceIntoGridStatic(items, pair, 4, 4);
            CheckEq("Grid: 2x2 finds free space", "1,0", pair.GridX + "," + pair.GridY);

            // No overlap: the placed 2x2 must not cover the occupied cell.
            items = new List<ShortcutItem>();
            items.Add(NewGridItem("tiny", 1, 0, 0));
            ShortcutItem big = NewGridItem("big", 3, -1, -1);
            MainForm.PlaceIntoGridStatic(items, big, 4, 4);
            Check("Grid: 3x3 avoids occupied cell",
                !CellsOccupied(big.GridX, big.GridY, 3, 0, 0, 1),
                "placed=" + big.GridX + "," + big.GridY);

            // A full grid falls back to (0,0) instead of throwing.
            items = new List<ShortcutItem>();
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    items.Add(NewGridItem("fill" + x + y, 1, x, y));
            ShortcutItem overflow = NewGridItem("overflow", 1, -1, -1);
            bool threw = false;
            try { MainForm.PlaceIntoGridStatic(items, overflow, 2, 2); }
            catch { threw = true; }
            Check("Grid: full grid no throw", !threw, "");
            CheckEq("Grid: full grid falls back to 0,0", "0,0",
                overflow.GridX + "," + overflow.GridY);

            // An item larger than the whole grid still gets a sane position.
            items = new List<ShortcutItem>();
            ShortcutItem huge = NewGridItem("huge", 4, -1, -1);
            threw = false;
            try { MainForm.PlaceIntoGridStatic(items, huge, 2, 2); }
            catch { threw = true; }
            Check("Grid: oversized item no throw", !threw, "");
            CheckEq("Grid: oversized item lands at 0,0", "0,0",
                huge.GridX + "," + huge.GridY);

            // Out-of-range Size values are clamped to 1x1, not left oversized.
            // Occupy (0,0) first so a missing clamp would fall back to (0,0) instead of (1,0).
            items = new List<ShortcutItem>();
            items.Add(NewGridItem("blocker", 1, 0, 0));
            ShortcutItem weird = NewGridItem("weird", 99, -1, -1);
            MainForm.PlaceIntoGridStatic(items, weird, 3, 3);
            CheckEq("Grid: oversized Size clamped", "1,0", weird.GridX + "," + weird.GridY);
            items = new List<ShortcutItem>();
            items.Add(NewGridItem("zero", 0, 0, 0)); // Size 0 occupies exactly one cell
            ShortcutItem afterZero = NewGridItem("after", 1, -1, -1);
            MainForm.PlaceIntoGridStatic(items, afterZero, 3, 3);
            CheckEq("Grid: Size 0 occupies one cell", "1,0",
                afterZero.GridX + "," + afterZero.GridY);

            // Negative GridX/GridY of an existing item means "unplaced": it must
            // not reserve any cells.
            items = new List<ShortcutItem>();
            items.Add(NewGridItem("unplaced", 1, -1, -1));
            ShortcutItem fresh = NewGridItem("fresh", 1, -1, -1);
            MainForm.PlaceIntoGridStatic(items, fresh, 3, 3);
            CheckEq("Grid: unplaced item reserves nothing", "0,0",
                fresh.GridX + "," + fresh.GridY);

            // The item already present in the list is skipped by reference, so
            // its own on-grid coordinates (0,0) never block it from staying at (0,0).
            items = new List<ShortcutItem>();
            ShortcutItem stale = NewGridItem("stale", 1, 0, 0);
            items.Add(stale);
            MainForm.PlaceIntoGridStatic(items, stale, 3, 3);
            CheckEq("Grid: item ignores its own stale cell", "0,0",
                stale.GridX + "," + stale.GridY);

            // A degenerate grid (0x0) places at (0,0) without touching anything.
            items = new List<ShortcutItem>();
            ShortcutItem degenerate = NewGridItem("degenerate", 1, -1, -1);
            threw = false;
            try { MainForm.PlaceIntoGridStatic(items, degenerate, 0, 0); }
            catch { threw = true; }
            Check("Grid: 0x0 grid no throw", !threw, "");
            CheckEq("Grid: 0x0 grid lands at 0,0", "0,0",
                degenerate.GridX + "," + degenerate.GridY);
        }

        private static ShortcutItem NewGridItem(string name, int size, int gx, int gy)
        {
            ShortcutItem it = new ShortcutItem();
            it.Name = name;
            it.Size = size;
            it.GridX = gx;
            it.GridY = gy;
            return it;
        }

        // True when the s x s block at (x, y) covers the single cell (ox, oy).
        private static bool CellsOccupied(int x, int y, int s, int ox, int oy, int os)
        {
            for (int dy = 0; dy < os; dy++)
                for (int dx = 0; dx < os; dx++)
                {
                    int cx = ox + dx, cy = oy + dy;
                    if (cx >= x && cx < x + s && cy >= y && cy < y + s) return true;
                }
            return false;
        }

        private static void TestMiniExplorerHelpers()
        {
            CheckEq("StripAnsi null", null, MiniExplorerForm.StripAnsi(null));
            CheckEq("StripAnsi plain", "hello world", MiniExplorerForm.StripAnsi("hello world"));
            CheckEq("StripAnsi CSI", "ok", MiniExplorerForm.StripAnsi("\x1b[32mok\x1b[0m"));
            CheckEq("StripAnsi OSC", "done", MiniExplorerForm.StripAnsi("\x1b]0;title\x07" + "done"));
            CheckEq("StripAnsi charset", "abc", MiniExplorerForm.StripAnsi("\x1b(Babc"));

            CheckEq("ExpandBookmarkCommand %1", "wt -d \"D:\\Proj\"",
                MiniExplorerForm.ExpandBookmarkCommand("wt -d \"%1\"", @"D:\Proj"));
            CheckEq("ExpandBookmarkCommand empty path", "wt -d \".\"",
                MiniExplorerForm.ExpandBookmarkCommand("wt -d \"%1\"", ""));
            CheckEq("ExpandBookmarkCommand no token", "dir /a",
                MiniExplorerForm.ExpandBookmarkCommand("dir /a", @"D:\Proj"));
        }

        private static void TestConsoleHostPrefixValidation()
        {
            Check("RunConsoleHost rejects empty", !ShellLauncher.RunConsoleHost("", "-"), "");
            Check("RunConsoleHost rejects wrong prefix", !ShellLauncher.RunConsoleHost("evil_pipe", "-"), "");
            Check("RunConsoleHost rejects traversal", !ShellLauncher.RunConsoleHost("tilettes_con_../x", "-"), "");
            Check("RunConsoleHost rejects spaces", !ShellLauncher.RunConsoleHost("tilettes_con_a b", "-"), "");
        }

        // Level 2, step 2.8: audit of the eight translation tables.
        private static void TestLocalizationTables()
        {
            Type[] tables = new Type[]
            {
                typeof(LangDe), typeof(LangEs), typeof(LangFr), typeof(LangIt),
                typeof(LangJa), typeof(LangPl), typeof(LangPt), typeof(LangZh)
            };
            foreach (Type t in tables)
            {
                FieldInfo fi = t.GetField("Table", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var dict = fi != null ? fi.GetValue(null) as Dictionary<string, string> : null;
                Check("Loc table present: " + t.Name, dict != null && dict.Count > 0, "");
                if (dict != null)
                {
                    Check("Loc table has Executable: " + t.Name, dict.ContainsKey("Executable:"), "");
                    Check("Loc table has Folder args: " + t.Name, dict.ContainsKey("Folder args:"), "");
                    Check("Loc table has Custom console...: " + t.Name, dict.ContainsKey("Custom console..."), "");

                    // Full audit of every entry: no null values, no blank
                    // values, and every "%1" placeholder in the English key
                    // survives in the translation.
                    int nullValues = 0;
                    int emptyValues = 0;
                    int placeholderLoss = 0;
                    int placeholderKeys = 0;
                    string firstBadValue = "";
                    string firstBadPlaceholder = "";
                    foreach (KeyValuePair<string, string> kv in dict)
                    {
                        string key = kv.Key == null ? "" : kv.Key;
                        if (kv.Value == null)
                        {
                            nullValues++;
                            if (firstBadValue.Length == 0) firstBadValue = key;
                        }
                        else if (kv.Value.Trim().Length == 0)
                        {
                            emptyValues++;
                            if (firstBadValue.Length == 0) firstBadValue = key;
                        }
                        if (key.IndexOf("%1", StringComparison.Ordinal) >= 0)
                        {
                            placeholderKeys++;
                            if (kv.Value == null ||
                                kv.Value.IndexOf("%1", StringComparison.Ordinal) < 0)
                            {
                                placeholderLoss++;
                                if (firstBadPlaceholder.Length == 0) firstBadPlaceholder = key;
                            }
                        }
                    }
                    Check("Loc no null values: " + t.Name, nullValues == 0,
                        "count=" + nullValues + " first=" + firstBadValue);
                    Check("Loc no empty values: " + t.Name, emptyValues == 0,
                        "count=" + emptyValues + " first=" + firstBadValue);
                    Check("Loc keeps %1 placeholders: " + t.Name, placeholderLoss == 0,
                        "lost=" + placeholderLoss + " of " + placeholderKeys +
                        " first=" + firstBadPlaceholder);
                    Check("Loc has %1 keys to audit: " + t.Name, placeholderKeys > 0,
                        "keys=" + placeholderKeys);
                }
            }

            // Supported language codes.
            Check("Loc: IsSupported ru", Loc.IsSupported("ru"), "");
            Check("Loc: IsSupported en", Loc.IsSupported("en"), "");
            Check("Loc: IsSupported is case-insensitive", Loc.IsSupported("RU"), "");
            Check("Loc: IsSupported rejects xx", !Loc.IsSupported("xx"), "");
            Check("Loc: IsSupported rejects empty", !Loc.IsSupported(""), "");
            Check("Loc: IsSupported rejects null", !Loc.IsSupported(null), "");
            Check("Loc: ten languages registered", Loc.Languages.Length == 10,
                "count=" + Loc.Languages.Length);
            foreach (string code in Loc.Languages)
            {
                Check("Loc: IsSupported " + code, Loc.IsSupported(code), "");
                string native = Loc.NativeName(code);
                Check("Loc: NativeName " + code,
                    native != null && native.Trim().Length > 0,
                    native == null ? "null" : native);
            }
            CheckEq("Loc: NativeName en", "English", Loc.NativeName("en"));
            CheckEq("Loc: NativeName unknown falls back to code", "xx", Loc.NativeName("xx"));
        }
    }
}
