using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WinPanel.Tests
{
    public static class Tests_Level3
    {
        public static int RunAll(string filter)
        {
            int ran = 0;
            if (Runner.Group(filter, "TestStaticHelpersLevel3", TestStaticHelpersLevel3)) ran++;
            if (Runner.Group(filter, "TestRealLnkAndCycles", TestRealLnkAndCycles)) ran++;
            if (Runner.Group(filter, "TestExecutePayload", TestExecutePayload)) ran++;
            if (Runner.Group(filter, "TestConsoleHostEndToEnd", TestConsoleHostEndToEnd)) ran++;
            return ran;
        }

        private static void TestStaticHelpersLevel3()
        {
            // UpdateChecker.ReleaseOldEnough (MinReleaseAgeHours = 24)
            DateTime now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
            Runner.Check("UpdateChecker: null publishedUtc allowed",
                UpdateChecker.ReleaseOldEnough(null, now), "");
            Runner.Check("UpdateChecker: 25h old allowed",
                UpdateChecker.ReleaseOldEnough(now.AddHours(-25), now), "");
            Runner.Check("UpdateChecker: exact 24h boundary allowed",
                UpdateChecker.ReleaseOldEnough(now.AddHours(-24), now), "");
            Runner.Check("UpdateChecker: 23h59m59s blocked",
                !UpdateChecker.ReleaseOldEnough(now.AddHours(-24).AddSeconds(1), now), "");
            Runner.Check("UpdateChecker: 0h old blocked",
                !UpdateChecker.ReleaseOldEnough(now, now), "");
            Runner.Check("UpdateChecker: future timestamp blocked",
                !UpdateChecker.ReleaseOldEnough(now.AddHours(5), now), "");

            // UwpApps.IsAppsFolderAumid
            Runner.Check("UwpApps: null AUMID false", !UwpApps.IsAppsFolderAumid(null), "");
            Runner.Check("UwpApps: empty AUMID false", !UwpApps.IsAppsFolderAumid(""), "");
            Runner.Check("UwpApps: normal exe false",
                !UwpApps.IsAppsFolderAumid(@"C:\Windows\notepad.exe"), "");
            Runner.Check("UwpApps: shell Desktop false",
                !UwpApps.IsAppsFolderAumid("shell:Desktop"), "");
            Runner.Check("UwpApps: AppsFolder without bang false",
                !UwpApps.IsAppsFolderAumid(@"shell:AppsFolder\SomePkg"), "");
            Runner.Check("UwpApps: valid Calculator AUMID true",
                UwpApps.IsAppsFolderAumid(@"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"), "");
            Runner.Check("UwpApps: case-insensitive AUMID true",
                UwpApps.IsAppsFolderAumid(@"SHELL:appsfolder\Vendor.App_12345!Main"), "");

            // UwpApps.FamilyOf
            Runner.CheckEq("UwpApps: FamilyOf null", null, UwpApps.FamilyOf(null));
            Runner.CheckEq("UwpApps: FamilyOf empty", null, UwpApps.FamilyOf(""));
            Runner.CheckEq("UwpApps: FamilyOf missing double underscore", null,
                UwpApps.FamilyOf("Name_1.0_x64_abc"));
            Runner.CheckEq("UwpApps: FamilyOf leading underscore", null,
                UwpApps.FamilyOf("_Name_1.0_x64__abc"));
            Runner.CheckEq("UwpApps: FamilyOf no version segment", null,
                UwpApps.FamilyOf("Name__abc"));
            Runner.CheckEq("UwpApps: FamilyOf Calculator x64",
                "Microsoft.WindowsCalculator_8wekyb3d8bbwe",
                UwpApps.FamilyOf("Microsoft.WindowsCalculator_11.2401.0.0_x64__8wekyb3d8bbwe"));
            Runner.CheckEq("UwpApps: FamilyOf neutral package",
                "Microsoft.Paint_8wekyb3d8bbwe",
                UwpApps.FamilyOf("Microsoft.Paint_11.2302.18.0_neutral__8wekyb3d8bbwe"));
            Runner.CheckEq("UwpApps: FamilyOf arm64 package",
                "Vendor.Tool_pub987",
                UwpApps.FamilyOf("Vendor.Tool_2.0.1.0_arm64__pub987"));

            // IconExtractor.IsNetworkPath (no real network probes)
            Runner.Check("IconExtractor: null path not network", !IconExtractor.IsNetworkPath(null), "");
            Runner.Check("IconExtractor: empty path not network", !IconExtractor.IsNetworkPath(""), "");
            Runner.Check("IconExtractor: UNC path is network",
                IconExtractor.IsNetworkPath(@"\\server\share\file.exe"), "");
            Runner.Check("IconExtractor: IP UNC path is network",
                IconExtractor.IsNetworkPath(@"\\192.168.1.10\c$\tool.exe"), "");
            Runner.Check("IconExtractor: relative path not network",
                !IconExtractor.IsNetworkPath(@"folder\file.txt"), "");
            Runner.Check("IconExtractor: shell path not network",
                !IconExtractor.IsNetworkPath(@"shell:AppsFolder\Pkg!App"), "");
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory);
            Runner.Check("IconExtractor: local system drive not network",
                !IconExtractor.IsNetworkPath(sysRoot), "root=" + sysRoot);
        }

        private static bool TryCreateRealLnk(object shell, string lnkPath, string targetPath, string workingDir, out string error)
        {
            error = null;
            object shortcut = null;
            try
            {
                shortcut = shell.GetType().InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null, shell, new object[] { lnkPath });
                shortcut.GetType().InvokeMember(
                    "TargetPath",
                    System.Reflection.BindingFlags.SetProperty,
                    null, shortcut, new object[] { targetPath });
                if (!string.IsNullOrEmpty(workingDir))
                {
                    shortcut.GetType().InvokeMember(
                        "WorkingDirectory",
                        System.Reflection.BindingFlags.SetProperty,
                        null, shortcut, new object[] { workingDir });
                }
                shortcut.GetType().InvokeMember(
                    "Save",
                    System.Reflection.BindingFlags.InvokeMethod,
                    null, shortcut, null);
                return File.Exists(lnkPath);
            }
            catch (Exception ex)
            {
                error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return false;
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                {
                    try { Marshal.FinalReleaseComObject(shortcut); } catch { }
                }
            }
        }

        private static void WriteSyntheticFolderLnk(string outPath, string targetPath)
        {
            Runner.WriteSyntheticLnk(outPath, targetPath, "", targetPath, "", null);
        }

        private static void TestRealLnkAndCycles()
        {
            string lnkDir = Path.Combine(Runner.tempDir, "lnk_l3");
            // Cyrillic + spaces for UTF-16 synthetic MS-SHLLINK tests (works on any locale).
            string realDir = Path.Combine(lnkDir, "Папка с пробелами");
            // ASCII + spaces for WScript.Shell COM tests: IWshShortcut.Save fails on
            // non-ANSI characters in TargetPath on EN-US / CP1252 Windows runners.
            string wshDir = Path.Combine(lnkDir, "Real Folder With Spaces");
            string realFile = Path.Combine(lnkDir, "sample_app.exe");
            Directory.CreateDirectory(realDir);
            Directory.CreateDirectory(wshDir);
            File.WriteAllText(realFile, "fake");

            // Synthetic cycle & 8-hop limit (independent of COM health, and
            // avoids WScript.Shell flattening/clearing .lnk-to-.lnk targets).
            string synA = Path.Combine(lnkDir, "syn_cyc_a.lnk");
            string synB = Path.Combine(lnkDir, "syn_cyc_b.lnk");
            WriteSyntheticFolderLnk(synA, synB);
            WriteSyntheticFolderLnk(synB, synA);
            Runner.CheckEq("RealLnk: synthetic cycle A points to B",
                synB, MainForm.ParseLnkLocalBasePath(synA));
            Runner.CheckEq("RealLnk: synthetic cycle B points to A",
                synA, MainForm.ParseLnkLocalBasePath(synB));
            Runner.CheckEq("RealLnk: synthetic cycle terminates on start",
                synA, MainForm.ResolveLnkChain(synA));
            Runner.CheckEq("RealLnk: synthetic cycle folder null",
                null, MainForm.ResolveShortcutFolder(synA, true));

            string synDir = Path.Combine(lnkDir, "syn_dir.lnk");
            string synHop = Path.Combine(lnkDir, "syn_hop.lnk");
            WriteSyntheticFolderLnk(synDir, realDir);
            WriteSyntheticFolderLnk(synHop, synDir);
            Runner.CheckEq("RealLnk: synthetic redirect chain follows .lnk",
                synDir, MainForm.ResolveLnkChain(synHop));
            Runner.CheckEq("RealLnk: synthetic redirect resolves folder",
                realDir, MainForm.ResolveShortcutFolder(synHop, true));

            string[] chain = new string[11];
            for (int i = 0; i < chain.Length; i++)
                chain[i] = Path.Combine(lnkDir, "hop_" + i + ".lnk");
            for (int i = 0; i < chain.Length - 1; i++)
                WriteSyntheticFolderLnk(chain[i], chain[i + 1]);
            WriteSyntheticFolderLnk(chain[chain.Length - 1], realDir);
            Runner.CheckEq("RealLnk: ResolveLnkChain enforces 8-hop cap",
                chain[8], MainForm.ResolveLnkChain(chain[0]));

            // Real WScript.Shell .lnk files.
            object wsh = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t != null) wsh = Activator.CreateInstance(t);
            }
            catch { wsh = null; }

            if (wsh == null)
            {
                Console.WriteLine("  [skip] WScript.Shell COM unavailable; synthetic cycle/hop checks ran.");
                return;
            }

            try
            {
                string err;
                string realDirLnk = Path.Combine(lnkDir, "real_folder.lnk");
                bool okDir = TryCreateRealLnk(wsh, realDirLnk, wshDir, null, out err);
                Runner.Check("RealLnk: WScript.Shell creates folder .lnk", okDir,
                    realDirLnk + (err != null ? " err=" + err : ""));
                if (okDir)
                {
                    string q = MainForm.ResolveShortcutFolder(realDirLnk, true);
                    string loud = MainForm.ResolveShortcutFolder(realDirLnk, false);
                    Runner.Check("RealLnk: folder .lnk resolves (quiet)",
                        string.Equals(wshDir, q, StringComparison.OrdinalIgnoreCase),
                        "expected=<" + wshDir + "> actual=<" + (q ?? "null") + ">");
                    Runner.Check("RealLnk: folder .lnk resolves (loud)",
                        string.Equals(wshDir, loud, StringComparison.OrdinalIgnoreCase),
                        "expected=<" + wshDir + "> actual=<" + (loud ?? "null") + ">");

                    // WScript.Shell dereferences .lnk targets on save, so verify
                    // the resulting shortcut still resolves directly to wshDir.
                    string hopLnk = Path.Combine(lnkDir, "real_hop1.lnk");
                    bool okHop = TryCreateRealLnk(wsh, hopLnk, realDirLnk, null, out err);
                    Runner.Check("RealLnk: creates redirect .lnk", okHop,
                        hopLnk + (err != null ? " err=" + err : ""));
                    if (okHop)
                    {
                        string viaHop = MainForm.ResolveShortcutFolder(hopLnk, true);
                        Runner.Check("RealLnk: redirect resolves to folder",
                            string.Equals(wshDir, viaHop, StringComparison.OrdinalIgnoreCase),
                            "expected=<" + wshDir + "> actual=<" + (viaHop ?? "null") + ">");
                    }
                }

                // Real file .lnk with WorkingDirectory must NOT resolve as a folder.
                string realFileLnk = Path.Combine(lnkDir, "real_file.lnk");
                bool okFile = TryCreateRealLnk(wsh, realFileLnk, realFile, wshDir, out err);
                Runner.Check("RealLnk: creates file .lnk", okFile,
                    realFileLnk + (err != null ? " err=" + err : ""));
                if (okFile)
                {
                    Runner.CheckEq("RealLnk: file .lnk quiet returns null",
                        null, MainForm.ResolveShortcutFolder(realFileLnk, true));
                    Runner.CheckEq("RealLnk: file .lnk loud returns null",
                        null, MainForm.ResolveShortcutFolder(realFileLnk, false));
                }
            }
            finally
            {
                if (Marshal.IsComObject(wsh))
                {
                    try { Marshal.FinalReleaseComObject(wsh); } catch { }
                }
            }
        }

        private static string EncodeTestPayload(string fileName, string args, string workDir, string verb)
        {
            string raw = (fileName ?? "") + "\n" + (args ?? "") + "\n" + (workDir ?? "") + "\n" + (verb ?? "");
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        }

        private static void TestExecutePayload()
        {
            // Invalid payloads must return false without launching anything.
            Runner.Check("ExecutePayload: null returns false", !ShellLauncher.ExecutePayload(null), "");
            Runner.Check("ExecutePayload: empty returns false", !ShellLauncher.ExecutePayload(""), "");
            Runner.Check("ExecutePayload: invalid base64 returns false",
                !ShellLauncher.ExecutePayload("!!!not-base64!!!"), "");
            Runner.Check("ExecutePayload: too few fields returns false",
                !ShellLauncher.ExecutePayload(Convert.ToBase64String(Encoding.UTF8.GetBytes("cmd.exe\n/c exit"))), "");
            Runner.Check("ExecutePayload: empty filename returns false",
                !ShellLauncher.ExecutePayload(EncodeTestPayload("", "/c exit", "", "")), "");
            Runner.Check("ExecutePayload: missing executable returns false",
                !ShellLauncher.ExecutePayload(EncodeTestPayload(
                    Path.Combine(Runner.tempDir, "definitely_missing_binary_12345.exe"), "", "", "")), "");

            // Safe positive end-to-end launch: cmd.exe creates a marker file
            // using a relative filename to verify FileName, Arguments, AND WorkingDirectory.
            string workDir = Path.Combine(Runner.tempDir, "payload_wd");
            Directory.CreateDirectory(workDir);
            string markerName = "payload_marker.txt";
            string markerPath = Path.Combine(workDir, markerName);
            string cmdExe = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            string payload = EncodeTestPayload(cmdExe, "/c echo PAYLOAD_OK> " + markerName, workDir, "");

            bool started = ShellLauncher.ExecutePayload(payload);
            Runner.Check("ExecutePayload: safe cmd payload returns true", started, cmdExe);

            string content = null;
            int deadline = Environment.TickCount + 5000;
            while (unchecked(deadline - Environment.TickCount) > 0)
            {
                if (File.Exists(markerPath))
                {
                    try
                    {
                        content = File.ReadAllText(markerPath, Encoding.ASCII);
                        if (content.IndexOf("PAYLOAD_OK", StringComparison.Ordinal) >= 0) break;
                    }
                    catch { }
                }
                Thread.Sleep(50);
            }
            Runner.Check("ExecutePayload: marker file created in WorkingDirectory",
                content != null && content.IndexOf("PAYLOAD_OK", StringComparison.Ordinal) >= 0,
                "exists=" + File.Exists(markerPath) + " content=<" + (content ?? "null") + ">");
            // Wait briefly for cmd.exe to release the marker file handle before tempDir cleanup.
            int releaseDeadline = Environment.TickCount + 2000;
            while (unchecked(releaseDeadline - Environment.TickCount) > 0 && File.Exists(markerPath))
            {
                try
                {
                    using (var fs = File.Open(markerPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        break;
                    }
                }
                catch { Thread.Sleep(25); }
            }
        }

        private static Encoding GetConsoleOemEncoding()
        {
            try { return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
            catch { }
            try { return Encoding.GetEncoding(866); }
            catch { }
            return Encoding.Default;
        }

        private static bool WaitForAllPipes(NamedPipeServerStream pIn, NamedPipeServerStream pOut, NamedPipeServerStream pErr, int timeoutMs)
        {
            IAsyncResult arIn = pIn.BeginWaitForConnection(null, null);
            IAsyncResult arOut = pOut.BeginWaitForConnection(null, null);
            IAsyncResult arErr = pErr.BeginWaitForConnection(null, null);
            NamedPipeServerStream[] pipes = new NamedPipeServerStream[] { pIn, pOut, pErr };
            IAsyncResult[] waits = new IAsyncResult[] { arIn, arOut, arErr };
            int deadline = Environment.TickCount + timeoutMs;
            bool ok = true;
            for (int i = 0; i < waits.Length; i++)
            {
                int remaining = unchecked(deadline - Environment.TickCount);
                if (remaining < 0) remaining = 0;
                if (!waits[i].AsyncWaitHandle.WaitOne(remaining))
                {
                    ok = false;
                    break;
                }
            }
            if (!ok)
            {
                for (int i = 0; i < waits.Length; i++)
                {
                    if (waits[i].IsCompleted)
                    {
                        try { pipes[i].EndWaitForConnection(waits[i]); } catch { }
                    }
                }
                return false;
            }
            pIn.EndWaitForConnection(arIn);
            pOut.EndWaitForConnection(arOut);
            pErr.EndWaitForConnection(arErr);
            return true;
        }

        private static Thread StartPipeReader(Stream pipe, Encoding enc, StringBuilder sink, object sinkLock)
        {
            var t = new Thread(delegate()
            {
                try
                {
                    // .NET 4.0 StreamReader overload (no leaveOpen); caller owns and disposes pipe.
                    var sr = new StreamReader(pipe, enc);
                    char[] buf = new char[1024];
                    int n;
                    while ((n = sr.Read(buf, 0, buf.Length)) > 0)
                    {
                        lock (sinkLock) { sink.Append(buf, 0, n); }
                    }
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
            return t;
        }

        private static bool WaitForMarker(StringBuilder sink, object sinkLock, string marker, int timeoutMs)
        {
            int deadline = Environment.TickCount + timeoutMs;
            while (unchecked(deadline - Environment.TickCount) > 0)
            {
                lock (sinkLock)
                {
                    if (sink.ToString().IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
                Thread.Sleep(25);
            }
            return false;
        }

        private static void TestConsoleHostEndToEnd()
        {
            Encoding enc = GetConsoleOemEncoding();
            bool oemSupportsCyrillic = string.Equals(
                enc.GetString(enc.GetBytes("привет")), "привет", StringComparison.Ordinal);

            string startDir = Path.Combine(Runner.tempDir, "con_start");
            string subDir = Path.Combine(Runner.tempDir, "con_sub");
            Directory.CreateDirectory(startDir);
            Directory.CreateDirectory(subDir);

            // --- Scenario A: workDir, echo, Cyrillic OEM, cd /d, stderr, exit < 2s ---
            string prefixA = "tilettes_con_" + Guid.NewGuid().ToString("N");
            string workDirArg = Convert.ToBase64String(Encoding.UTF8.GetBytes(startDir));
            NamedPipeServerStream pIn = null;
            NamedPipeServerStream pOut = null;
            NamedPipeServerStream pErr = null;
            Thread hostThread = null;
            Thread tOut = null;
            Thread tErr = null;
            bool hostOk = false;
            var outBuf = new StringBuilder();
            var errBuf = new StringBuilder();
            object outLock = new object();
            object errLock = new object();

            try
            {
                pIn = new NamedPipeServerStream(prefixA + "_in", PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                pOut = new NamedPipeServerStream(prefixA + "_out", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                pErr = new NamedPipeServerStream(prefixA + "_err", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

                hostThread = new Thread(delegate()
                {
                    hostOk = ShellLauncher.RunConsoleHost(prefixA, workDirArg);
                });
                hostThread.IsBackground = true;
                hostThread.Start();

                bool connected = WaitForAllPipes(pIn, pOut, pErr, 5000);
                Runner.Check("ConsoleHost: pipes connected", connected, prefixA);
                if (connected)
                {
                    tOut = StartPipeReader(pOut, enc, outBuf, outLock);
                    tErr = StartPipeReader(pErr, enc, errBuf, errLock);

                    // Disable command echo so stdout assertions match real output,
                    // not echoed stdin command lines.
                    byte[] cmdBytes = enc.GetBytes(
                        "@echo off\r\n" +
                        "echo INIT_CD=%CD%\r\n" +
                        "echo HELLO_UT_123\r\n" +
                        (oemSupportsCyrillic ? "echo привет\r\n" : "") +
                        "cd /d \"" + subDir + "\"\r\n" +
                        "echo SUB_CD=%CD%\r\n" +
                        "echo ERR_UT_456 1>&2\r\n");
                    pIn.Write(cmdBytes, 0, cmdBytes.Length);
                    pIn.Flush();

                    bool gotStd = WaitForMarker(outBuf, outLock, "SUB_CD=" + subDir, 5000);
                    bool gotErr = WaitForMarker(errBuf, errLock, "ERR_UT_456", 5000);

                    Stopwatch swExit = Stopwatch.StartNew();
                    byte[] exitBytes = enc.GetBytes("exit\r\n");
                    pIn.Write(exitBytes, 0, exitBytes.Length);
                    pIn.Flush();
                    bool exitedInTime = hostThread.Join(2000);
                    swExit.Stop();

                    if (tOut != null) tOut.Join(1000);
                    if (tErr != null) tErr.Join(1000);

                    string stdText;
                    string errText;
                    lock (outLock) { stdText = outBuf.ToString(); }
                    lock (errLock) { errText = errBuf.ToString(); }

                    Runner.Check("ConsoleHost: initial working dir applied",
                        stdText.IndexOf("INIT_CD=" + startDir, StringComparison.OrdinalIgnoreCase) >= 0,
                        "expected=<" + startDir + ">");
                    Runner.Check("ConsoleHost: stdout echo received",
                        stdText.IndexOf("HELLO_UT_123", StringComparison.Ordinal) >= 0, "");
                    if (oemSupportsCyrillic)
                    {
                        Runner.Check("ConsoleHost: cyrillic OEM echo received",
                            stdText.IndexOf("привет", StringComparison.Ordinal) >= 0,
                            "cp=" + enc.CodePage);
                    }
                    Runner.Check("ConsoleHost: cd /d changed directory", gotStd,
                        "expected=<" + subDir + ">");
                    Runner.Check("ConsoleHost: stderr received on err pipe", gotErr,
                        "err=<" + errText + ">");
                    Runner.Check("ConsoleHost: exit finishes under 2s",
                        exitedInTime && hostOk,
                        "exited=" + exitedInTime + " ok=" + hostOk + " ms=" + swExit.ElapsedMilliseconds);
                }
            }
            finally
            {
                try { if (pIn != null) pIn.Dispose(); } catch { }
                try { if (pOut != null) pOut.Dispose(); } catch { }
                try { if (pErr != null) pErr.Dispose(); } catch { }
                if (hostThread != null) hostThread.Join(6000);
                if (tOut != null) tOut.Join(500);
                if (tErr != null) tErr.Join(500);
            }

            // --- Scenario B: forced pipeIn close must terminate cmd.exe ---
            string prefixB = "tilettes_con_" + Guid.NewGuid().ToString("N");
            NamedPipeServerStream pInB = null;
            NamedPipeServerStream pOutB = null;
            NamedPipeServerStream pErrB = null;
            Thread hostThreadB = null;
            Thread tOutB = null;
            Thread tErrB = null;
            bool hostOkB = false;
            var outBufB = new StringBuilder();
            var errBufB = new StringBuilder();
            object outLockB = new object();
            object errLockB = new object();

            try
            {
                pInB = new NamedPipeServerStream(prefixB + "_in", PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                pOutB = new NamedPipeServerStream(prefixB + "_out", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                pErrB = new NamedPipeServerStream(prefixB + "_err", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

                hostThreadB = new Thread(delegate()
                {
                    hostOkB = ShellLauncher.RunConsoleHost(prefixB, "-");
                });
                hostThreadB.IsBackground = true;
                hostThreadB.Start();

                bool connectedB = WaitForAllPipes(pInB, pOutB, pErrB, 5000);
                Runner.Check("ConsoleHost: close-test pipes connected", connectedB, prefixB);
                if (connectedB)
                {
                    tOutB = StartPipeReader(pOutB, enc, outBufB, outLockB);
                    tErrB = StartPipeReader(pErrB, enc, errBufB, errLockB);
                    byte[] ping = enc.GetBytes("echo ALIVE_BEFORE_CLOSE\r\n");
                    pInB.Write(ping, 0, ping.Length);
                    pInB.Flush();
                    bool alive = WaitForMarker(outBufB, outLockB, "ALIVE_BEFORE_CLOSE", 5000);
                    Runner.Check("ConsoleHost: cmd active before forced pipe close", alive, "");

                    Stopwatch swClose = Stopwatch.StartNew();
                    pInB.Dispose();
                    pInB = null;
                    bool stopped = hostThreadB.Join(3000);
                    swClose.Stop();
                    Runner.Check("ConsoleHost: forced pipeIn close terminates cmd",
                        stopped && hostOkB,
                        "stopped=" + stopped + " ok=" + hostOkB + " ms=" + swClose.ElapsedMilliseconds);
                }
            }
            finally
            {
                try { if (pInB != null) pInB.Dispose(); } catch { }
                try { if (pOutB != null) pOutB.Dispose(); } catch { }
                try { if (pErrB != null) pErrB.Dispose(); } catch { }
                if (hostThreadB != null) hostThreadB.Join(6000);
                if (tOutB != null) tOutB.Join(500);
                if (tErrB != null) tErrB.Join(500);
            }
        }
    }
}
