using System;
using System.Collections.Generic;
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

            tempDir = Path.Combine(Path.GetTempPath(), "tilettes_ut_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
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
                if (RunExtraSuites(filter) > 0) anyGroupRun = true;
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }

            Console.WriteLine("Tests passed: " + passed + ", failed: " + failed);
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
                if (!t.IsPublic) continue;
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

        // Runs a single test group when it matches the filter.
        private static void Group(string filter, string name, Action body)
        {
            if (!MatchFilter(name, filter)) return;
            anyGroupRun = true;
            body();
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

        private static void WriteSyntheticLnk(string outPath, string ansiBase, string ansiSuffix, string uniBase, string uniSuffix, string workingDirUtf16)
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
                }
            }
        }
    }
}
