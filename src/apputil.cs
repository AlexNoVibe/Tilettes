using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace WinPanel
{
    // Windows autostart entry management.
    // Uses Task Scheduler (LogonTrigger without delay) so Windows starts the app
    // immediately on logon, bypassing Explorer's ~10s Run-key startup delay.
    // Falls back to HKCU ...\Run if Task Scheduler is unavailable.
    public static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Tilettes";
        // Registry value / task name written by the builds before the rename.
        private const string LegacyValueName = "WinPanel";

        private const int TaskTriggerLogon = 9;
        private const int TaskActionExec = 0;
        private const int TaskCreateOrUpdate = 6;
        private const int TaskLogonInteractiveToken = 3;
        private const int TaskRunLevelLua = 0;
        private const int TaskRunLevelHighest = 1;
        private const int TaskInstancesIgnoreNew = 2;
        private const int TaskPriorityAboveNormal = 4; // Windows default is 7 (Below Normal / throttled on logon)
        private static readonly object applyLock = new object();

        public static void Apply(bool enabled, bool minimized)
        {
            lock (applyLock)
            {
                try
                {
                    if (ApplyScheduledTask(enabled, minimized, false))
                    {
                        RemoveRegistryRun();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write("AutoStart TaskScheduler failed, falling back to Run key", ex);
                }

                ApplyRegistryRun(enabled, minimized);
            }
        }

        public static bool ApplyScheduledTaskElevated(bool minimized)
        {
            lock (applyLock)
            {
                try
                {
                    if (ApplyScheduledTask(true, minimized, true))
                    {
                        RemoveRegistryRun();
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Write("AutoStart elevated TaskScheduler failed", ex);
                }
                return false;
            }
        }

        private static volatile int isElevatedCached = -1;

        public static bool IsElevated()
        {
            int c = isElevatedCached;
            if (c >= 0) return c == 1;
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var p = new System.Security.Principal.WindowsPrincipal(id);
                    bool elev = p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                    isElevatedCached = elev ? 1 : 0;
                    return elev;
                }
            }
            catch { return false; }
        }

        // Installs the logon task with Highest (administrator) run level,
        // prompting UAC once if the current process is not elevated.
        public static bool InstallElevatedTask(bool minimized, out bool cancelled)
        {
            cancelled = false;
            if (IsElevated()) return ApplyScheduledTaskElevated(minimized);
            try
            {
                string exe = System.Windows.Forms.Application.ExecutablePath;
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--install-admin-autostart" + (minimized ? " --minimized" : ""),
                    WorkingDirectory = System.IO.Path.GetDirectoryName(exe) ?? "",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                using (var proc = System.Diagnostics.Process.Start(psi))
                {
                    if (proc == null) return false;
                    proc.WaitForExit();
                    return proc.ExitCode == 0;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) cancelled = true; // ERROR_CANCELLED (UAC declined)
                else AppLog.Write("AutoStart InstallElevatedTask", ex);
                return false;
            }
            catch (Exception ex)
            {
                AppLog.Write("AutoStart InstallElevatedTask", ex);
                return false;
            }
        }

        private static object ComGet(object target, string name)
        {
            return target.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, target, null);
        }

        private static object ComGetIndexed(object target, string name, int index)
        {
            return target.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, target, new object[] { index });
        }

        private static void ComSet(object target, string name, object value)
        {
            target.GetType().InvokeMember(name, System.Reflection.BindingFlags.SetProperty, null, target, new object[] { value });
        }

        private static object ComCall(object target, string name, params object[] args)
        {
            return target.GetType().InvokeMember(name, System.Reflection.BindingFlags.InvokeMethod, null, target, args);
        }

        private static void ReleaseCom(ref object com)
        {
            if (com != null)
            {
                try { Marshal.ReleaseComObject(com); } catch { }
                com = null;
            }
        }

        private static bool ApplyScheduledTask(bool enabled, bool minimized, bool highest)
        {
            Type serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType == null) return false;

            object service = Activator.CreateInstance(serviceType);
            object folder = null, td = null, regInfo = null, principal = null, settings = null;
            object triggers = null, trigger = null, actions = null, action = null;
            try
            {
                ComCall(service, "Connect");
                folder = ComCall(service, "GetFolder", "\\");

                DeleteTaskIfExists(folder, LegacyValueName);
                if (!enabled)
                {
                    DeleteTaskIfExists(folder, ValueName);
                    return true;
                }

                string exe = System.Windows.Forms.Application.ExecutablePath;
                string args = minimized ? "--minimized" : "";
                string workDir = System.IO.Path.GetDirectoryName(exe) ?? "";
                string userId = GetCurrentUserName();

                if (IsTaskUpToDate(folder, ValueName, exe, args, workDir, userId, highest))
                    return true;

                td = ComCall(service, "NewTask", 0);
                regInfo = ComGet(td, "RegistrationInfo");
                ComSet(regInfo, "Description", "Tilettes immediate autostart");

                principal = ComGet(td, "Principal");
                if (!string.IsNullOrEmpty(userId))
                    ComSet(principal, "UserId", userId);
                ComSet(principal, "LogonType", TaskLogonInteractiveToken);
                ComSet(principal, "RunLevel", highest ? TaskRunLevelHighest : TaskRunLevelLua);

                settings = ComGet(td, "Settings");
                ComSet(settings, "Enabled", true);
                ComSet(settings, "DisallowStartIfOnBatteries", false);
                ComSet(settings, "StopIfGoingOnBatteries", false);
                ComSet(settings, "ExecutionTimeLimit", "PT0S");
                ComSet(settings, "StartWhenAvailable", true);
                ComSet(settings, "AllowDemandStart", true);
                ComSet(settings, "MultipleInstances", TaskInstancesIgnoreNew);
                ComSet(settings, "Hidden", false);
                ComSet(settings, "Priority", TaskPriorityAboveNormal);

                triggers = ComGet(td, "Triggers");
                trigger = ComCall(triggers, "Create", TaskTriggerLogon);
                ComSet(trigger, "Enabled", true);
                ComSet(trigger, "Delay", "PT0S");
                if (!string.IsNullOrEmpty(userId))
                    ComSet(trigger, "UserId", userId);

                actions = ComGet(td, "Actions");
                action = ComCall(actions, "Create", TaskActionExec);
                ComSet(action, "Path", exe);
                ComSet(action, "Arguments", args);
                ComSet(action, "WorkingDirectory", workDir);

                object regTask = ComCall(folder, "RegisterTaskDefinition",
                    ValueName,
                    td,
                    TaskCreateOrUpdate,
                    null,
                    null,
                    TaskLogonInteractiveToken,
                    null);
                ReleaseCom(ref regTask);
                AppLog.Write("AutoStart: TaskScheduler task registered (priority=" + TaskPriorityAboveNormal + ")");
                return true;
            }
            finally
            {
                ReleaseCom(ref action);
                ReleaseCom(ref actions);
                ReleaseCom(ref trigger);
                ReleaseCom(ref triggers);
                ReleaseCom(ref settings);
                ReleaseCom(ref principal);
                ReleaseCom(ref regInfo);
                ReleaseCom(ref td);
                ReleaseCom(ref folder);
                try { Marshal.FinalReleaseComObject(service); } catch { }
            }
        }

        private static bool IsTaskUpToDate(object folder, string taskName, string exe, string args, string workDir, string userId, bool requireHighest)
        {
            object task = null, def = null, principal = null, triggers = null, actions = null;
            object trigger = null, settings = null, action = null, a0 = null;
            try
            {
                task = ComCall(folder, "GetTask", taskName);
                if (task == null || !Convert.ToBoolean(ComGet(task, "Enabled"))) return false;

                def = ComGet(task, "Definition");
                principal = ComGet(def, "Principal");
                int runLevel = Convert.ToInt32(ComGet(principal, "RunLevel"));
                if (requireHighest && runLevel != TaskRunLevelHighest) return false;

                triggers = ComGet(def, "Triggers");
                actions = ComGet(def, "Actions");
                int trigCount = Convert.ToInt32(ComGet(triggers, "Count"));
                int actCount = Convert.ToInt32(ComGet(actions, "Count"));
                if (!requireHighest && runLevel == TaskRunLevelHighest)
                {
                    // Preserve an already-installed elevated task unless path/args changed;
                    // a non-elevated process cannot overwrite a Highest task anyway.
                    if (trigCount == 1 && actCount == 1)
                    {
                        a0 = ComGetIndexed(actions, "Item", 1);
                        string p0 = Convert.ToString(ComGet(a0, "Path")) ?? "";
                        string arg0 = Convert.ToString(ComGet(a0, "Arguments")) ?? "";
                        if (string.Equals(p0, exe, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(arg0, args, StringComparison.Ordinal))
                            return true;
                    }
                }
                if (trigCount != 1 || actCount != 1) return false;

                trigger = ComGetIndexed(triggers, "Item", 1);
                if (Convert.ToInt32(ComGet(trigger, "Type")) != TaskTriggerLogon || !Convert.ToBoolean(ComGet(trigger, "Enabled"))) return false;
                string delay = Convert.ToString(ComGet(trigger, "Delay"));
                if (!string.IsNullOrEmpty(delay) && !string.Equals(delay, "PT0S", StringComparison.OrdinalIgnoreCase)) return false;
                string trigUser = Convert.ToString(ComGet(trigger, "UserId")) ?? "";
                if (!string.IsNullOrEmpty(userId) && !string.Equals(trigUser, userId, StringComparison.OrdinalIgnoreCase))
                    return false;

                settings = ComGet(def, "Settings");
                if (Convert.ToBoolean(ComGet(settings, "DisallowStartIfOnBatteries")) || Convert.ToBoolean(ComGet(settings, "StopIfGoingOnBatteries"))) return false;
                if (Convert.ToInt32(ComGet(settings, "Priority")) != TaskPriorityAboveNormal) return false;
                if (!string.Equals(Convert.ToString(ComGet(settings, "ExecutionTimeLimit")) ?? "", "PT0S", StringComparison.OrdinalIgnoreCase))
                    return false;

                action = ComGetIndexed(actions, "Item", 1);
                if (Convert.ToInt32(ComGet(action, "Type")) != TaskActionExec) return false;
                if (!string.Equals(Convert.ToString(ComGet(action, "Path")) ?? "", exe, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals(Convert.ToString(ComGet(action, "Arguments")) ?? "", args, StringComparison.Ordinal)) return false;
                if (!string.Equals(Convert.ToString(ComGet(action, "WorkingDirectory")) ?? "", workDir, StringComparison.OrdinalIgnoreCase)) return false;

                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                ReleaseCom(ref a0);
                ReleaseCom(ref action);
                ReleaseCom(ref settings);
                ReleaseCom(ref trigger);
                ReleaseCom(ref actions);
                ReleaseCom(ref triggers);
                ReleaseCom(ref principal);
                ReleaseCom(ref def);
                ReleaseCom(ref task);
            }
        }

        private static void DeleteTaskIfExists(object folder, string taskName)
        {
            try { ComCall(folder, "DeleteTask", taskName, 0); }
            catch { }
        }

        private static string GetCurrentUserName()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return id != null ? id.Name : "";
            }
            catch
            {
                return "";
            }
        }

        private static void RemoveRegistryRun()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return;
                    if (Array.IndexOf(key.GetValueNames(), LegacyValueName) >= 0)
                        key.DeleteValue(LegacyValueName, false);
                    if (Array.IndexOf(key.GetValueNames(), ValueName) >= 0)
                        key.DeleteValue(ValueName, false);
                }
            }
            catch { }
        }

        private static void ApplyRegistryRun(bool enabled, bool minimized)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return;
                    // The old name would otherwise linger and autostart a second copy.
                    if (Array.IndexOf(key.GetValueNames(), LegacyValueName) >= 0)
                        key.DeleteValue(LegacyValueName, false);
                    if (enabled)
                    {
                        string exe = System.Windows.Forms.Application.ExecutablePath;
                        string val = "\"" + exe + "\"" + (minimized ? " --minimized" : "");
                        key.SetValue(ValueName, val);
                    }
                    else
                    {
                        if (Array.IndexOf(key.GetValueNames(), ValueName) >= 0)
                            key.DeleteValue(ValueName, false);
                    }
                }
            }
            catch { }
        }
    }

    // One running copy per machine: a second launch notifies the first copy and
    // exits, so launching from a shortcut never duplicates windows. BOTH name
    // generations are locked (pre-rename "WinPanel" and current "Tilettes") so an
    // old and a new exe can never run side by side and fight over the data files.
    public static class SingleInstance
    {
        public static readonly int ShowMessage = (int)RegisterWindowMessage("TilettesShow_9f2a41");
        public static readonly int LegacyShowMessage = (int)RegisterWindowMessage("WinPanelShow_9f2a41");

        // Two name generations of the product (WinPanel -> Tilettes).
        private static readonly string[] MutexNames = new string[]
        {
            "WinPanel_SingleInstance_9f2a41",
            "Tilettes_SingleInstance_9f2a41"
        };

        private static readonly System.Collections.Generic.List<Mutex> heldMutexes = new System.Collections.Generic.List<Mutex>();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public static bool Start()
        {
            // Test hook: a second copy for screenshot automation must not be
            // rejected by the single-instance guard.
            try
            {
                if (string.Equals(Environment.GetEnvironmentVariable("WINPANEL_ALLOW_MULTI"), "1", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
            try
            {
                foreach (var name in MutexNames)
                {
                    bool created;
                    var m = new Mutex(true, name, out created);
                    if (!created)
                    {
                        m.Dispose();
                        ReleaseHeld();
                        NotifyExisting();
                        return false;
                    }
                    heldMutexes.Add(m);
                }
                return true;
            }
            catch
            {
                return true; // fail open: a broken mutex must not block the app
            }
        }

        private static void ReleaseHeld()
        {
            foreach (var m in heldMutexes)
            {
                try { m.ReleaseMutex(); } catch { }
                try { m.Dispose(); } catch { }
            }
            heldMutexes.Clear();
        }

        public static void NotifyExisting()
        {
            try { PostMessage((IntPtr)0xFFFF, ShowMessage, (IntPtr)0x4242, IntPtr.Zero); } catch { }
            try { PostMessage((IntPtr)0xFFFF, LegacyShowMessage, (IntPtr)0x4242, IntPtr.Zero); } catch { }
        }
    }

    // Central app identity: bump AppVersion on every release tag (v0.5 = "0.5").
    public static class AppInfo
    {
        public const string AppVersion = "1.4.2";
        public const string RepoUrl = "https://github.com/AlexNoVibe/Tilettes";
        public const string IssuesUrl = RepoUrl + "/issues";
        public const string ReleasesUrl = RepoUrl + "/releases";
        public const string ReleasesLatestUrl = ReleasesUrl + "/latest";
        // Public REST endpoint used by UpdateChecker (no auth, needs a User-Agent).
        public const string ReleasesApiUrl = "https://api.github.com/repos/AlexNoVibe/Tilettes/releases/latest";
        public const string DonateUrl = RepoUrl + "#donate";
    }

    // Launches external apps, folders, documents, and URLs.
    // When Tilettes runs as a regular user, delegates directly to Process.Start
    // with zero behavioral change.
    // When Tilettes runs elevated (e.g. via the admin autostart task), duplicates
    // the desktop explorer.exe non-elevated primary token via CreateProcessWithTokenW
    // and spawns a short-lived `--shell-exec` helper of Tilettes itself so child
    // processes inherit the standard user token, and an explicit "runas" verb
    // triggers a real UAC prompt.
    public static class ShellLauncher
    {
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint TokenQuery = 0x0008;
        private const uint TokenDuplicate = 0x0002;
        private const uint MaximumAllowed = 0x02000000;
        private const int SecurityImpersonation = 2;
        private const int TokenPrimary = 1;
        private const uint CreateNoWindow = 0x08000000;
        private const uint WAIT_OBJECT_0 = 0x00000000;
        private const uint WAIT_TIMEOUT = 0x00000102;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(
            IntPtr hExistingToken,
            uint dwDesiredAccess,
            IntPtr lpTokenAttributes,
            int ImpersonationLevel,
            int TokenType,
            out IntPtr phNewToken);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessWithTokenW(
            IntPtr hToken,
            uint dwLogonFlags,
            string lpApplicationName,
            string lpCommandLine,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public uint dwProcessId;
            public uint dwThreadId;
        }

        public static void Start(string fileName)
        {
            Start(fileName, null);
        }

        public static void Start(string fileName, string arguments)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments ?? "",
                UseShellExecute = true
            });
        }

        public static void Start(System.Diagnostics.ProcessStartInfo psi)
        {
            if (psi == null) return;
            if (!AutoStart.IsElevated())
            {
                using (System.Diagnostics.Process.Start(psi)) { }
                return;
            }

            if (TryLaunchNonElevatedHelper(psi))
                return;

            AppLog.Write("ShellLauncher: non-elevated helper unavailable, falling back to Process.Start for " + (psi.FileName ?? ""));
            using (System.Diagnostics.Process.Start(psi)) { }
        }

        public static bool ExecutePayload(string base64)
        {
            try
            {
                if (string.IsNullOrEmpty(base64)) return false;
                string raw = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64));
                string[] parts = raw.Split('\n');
                if (parts.Length < 4 || string.IsNullOrEmpty(parts[0])) return false;

                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = parts[0],
                    UseShellExecute = true
                };
                if (!string.IsNullOrEmpty(parts[1])) psi.Arguments = parts[1];
                if (!string.IsNullOrEmpty(parts[2])) psi.WorkingDirectory = parts[2];
                if (!string.IsNullOrEmpty(parts[3])) psi.Verb = parts[3];

                using (System.Diagnostics.Process.Start(psi)) { }
                return true;
            }
            catch (System.ComponentModel.Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223) return true; // UAC cancelled
                AppLog.Write("ShellLauncher.ExecutePayload Win32Exception", wex);
                return false;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.ExecutePayload", ex);
                return false;
            }
        }

        private static string EncodePayload(System.Diagnostics.ProcessStartInfo psi)
        {
            string f = (psi.FileName ?? "").Replace("\n", " ");
            string a = (psi.Arguments ?? "").Replace("\n", " ");
            string w = (psi.WorkingDirectory ?? "").Replace("\n", " ");
            string v = (psi.Verb ?? "").Replace("\n", " ");
            string raw = f + "\n" + a + "\n" + w + "\n" + v;
            return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(raw));
        }

        private static bool TryDuplicateShellToken(out IntPtr hPrimaryToken)
        {
            hPrimaryToken = IntPtr.Zero;
            IntPtr hShellProc = IntPtr.Zero;
            IntPtr hShellToken = IntPtr.Zero;
            try
            {
                IntPtr shellWnd = GetShellWindow();
                if (shellWnd == IntPtr.Zero) return false;

                uint shellPid = 0;
                GetWindowThreadProcessId(shellWnd, out shellPid);
                if (shellPid == 0) return false;

                hShellProc = OpenProcess(ProcessQueryLimitedInformation, false, shellPid);
                if (hShellProc == IntPtr.Zero) return false;

                if (!OpenProcessToken(hShellProc, TokenDuplicate | TokenQuery, out hShellToken))
                    return false;

                if (!DuplicateTokenEx(hShellToken, MaximumAllowed, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out hPrimaryToken))
                {
                    hPrimaryToken = IntPtr.Zero;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.TryDuplicateShellToken", ex);
                if (hPrimaryToken != IntPtr.Zero) CloseHandle(hPrimaryToken);
                hPrimaryToken = IntPtr.Zero;
                return false;
            }
            finally
            {
                if (hShellToken != IntPtr.Zero) CloseHandle(hShellToken);
                if (hShellProc != IntPtr.Zero) CloseHandle(hShellProc);
            }
        }

        private static bool TryLaunchNonElevatedHelper(System.Diagnostics.ProcessStartInfo psi)
        {
            IntPtr hPrimaryToken = IntPtr.Zero;
            var pi = new PROCESS_INFORMATION();
            try
            {
                if (!TryDuplicateShellToken(out hPrimaryToken))
                    return false;

                string exe = System.Windows.Forms.Application.ExecutablePath;
                string cmdLine = "\"" + exe + "\" --shell-exec " + EncodePayload(psi);
                string workDir = System.IO.Path.GetDirectoryName(exe) ?? "";

                var si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(typeof(STARTUPINFO));

                if (!CreateProcessWithTokenW(hPrimaryToken, 0, null, cmdLine, 0, IntPtr.Zero, workDir, ref si, out pi))
                {
                    AppLog.Write("ShellLauncher: CreateProcessWithTokenW failed, err=" + Marshal.GetLastWin32Error());
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.TryLaunchNonElevatedHelper", ex);
                return false;
            }
            finally
            {
                if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                if (hPrimaryToken != IntPtr.Zero) CloseHandle(hPrimaryToken);
            }
        }

        // Synchronized wrapper around a native process handle so UI, StopShell,
        // and the exit-watcher thread never reuse a PID or touch a closed handle.
        public sealed class ConsoleHostHandle : IDisposable
        {
            private readonly object sync = new object();
            private IntPtr handle;
            private bool closed;

            internal ConsoleHostHandle(IntPtr hProcess)
            {
                handle = hProcess;
            }

            public bool IsAlive()
            {
                lock (sync)
                {
                    if (closed || handle == IntPtr.Zero) return false;
                    return WaitForSingleObject(handle, 0) == WAIT_TIMEOUT;
                }
            }

            public void Terminate()
            {
                lock (sync)
                {
                    if (closed || handle == IntPtr.Zero) return;
                    if (WaitForSingleObject(handle, 0) == WAIT_TIMEOUT)
                    {
                        try { TerminateProcess(handle, 1); } catch { }
                    }
                }
            }

            public void Dispose()
            {
                lock (sync)
                {
                    if (closed) return;
                    closed = true;
                    if (handle != IntPtr.Zero)
                    {
                        CloseHandle(handle);
                        handle = IntPtr.Zero;
                    }
                }
            }
        }

        private static bool IsValidConsolePipePrefix(string pipePrefix)
        {
            if (string.IsNullOrEmpty(pipePrefix) || !pipePrefix.StartsWith("tilettes_con_", StringComparison.Ordinal))
                return false;
            for (int i = 0; i < pipePrefix.Length; i++)
            {
                char c = pipePrefix[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        private static SecurityIdentifier TryGetShellTokenUserSid()
        {
            IntPtr hPrimaryToken = IntPtr.Zero;
            try
            {
                if (!TryDuplicateShellToken(out hPrimaryToken)) return null;
                using (var id = new WindowsIdentity(hPrimaryToken))
                    return id.User;
            }
            catch { return null; }
            finally
            {
                if (hPrimaryToken != IntPtr.Zero) CloseHandle(hPrimaryToken);
            }
        }

        // Builds a PipeSecurity granting access to the current elevated user SID
        // and, when different (over-the-shoulder admin), to the desktop shell
        // user SID so the non-elevated helper can connect. Returns null on
        // failure rather than an empty deny-all DACL.
        public static PipeSecurity CreateUserPipeSecurity()
        {
            try
            {
                SecurityIdentifier currentSid = null;
                using (var id = WindowsIdentity.GetCurrent())
                    currentSid = id.User;
                if (currentSid == null) return null;

                var ps = new PipeSecurity();
                ps.AddAccessRule(new PipeAccessRule(currentSid, PipeAccessRights.FullControl, AccessControlType.Allow));
                SecurityIdentifier shellSid = TryGetShellTokenUserSid();
                if (shellSid != null && !shellSid.Equals(currentSid))
                    ps.AddAccessRule(new PipeAccessRule(shellSid, PipeAccessRights.ReadWrite, AccessControlType.Allow));
                return ps;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.CreateUserPipeSecurity", ex);
                return null;
            }
        }

        // Spawns a hidden non-elevated `--console-host` helper using the
        // desktop shell token. Returns a synchronized handle to the child
        // process (no PID reuse risk) or null on failure.
        public static ConsoleHostHandle TryLaunchNonElevatedConsoleHost(string pipePrefix, string workDir)
        {
            if (!IsValidConsolePipePrefix(pipePrefix)) return null;
            IntPtr hPrimaryToken = IntPtr.Zero;
            var pi = new PROCESS_INFORMATION();
            bool handedOff = false;
            try
            {
                if (!TryDuplicateShellToken(out hPrimaryToken))
                    return null;

                string exe = System.Windows.Forms.Application.ExecutablePath;
                string wdArg = string.IsNullOrEmpty(workDir)
                    ? "-"
                    : Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(workDir));
                string cmdLine = "\"" + exe + "\" --console-host " + pipePrefix + " " + wdArg;
                string exeDir = System.IO.Path.GetDirectoryName(exe) ?? "";

                var si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(typeof(STARTUPINFO));

                if (!CreateProcessWithTokenW(hPrimaryToken, 0, null, cmdLine, CreateNoWindow, IntPtr.Zero, exeDir, ref si, out pi))
                {
                    AppLog.Write("ShellLauncher: console-host CreateProcessWithTokenW failed, err=" + Marshal.GetLastWin32Error());
                    return null;
                }
                handedOff = true;
                return new ConsoleHostHandle(pi.hProcess);
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.TryLaunchNonElevatedConsoleHost", ex);
                return null;
            }
            finally
            {
                if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                if (!handedOff && pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                if (hPrimaryToken != IntPtr.Zero) CloseHandle(hPrimaryToken);
            }
        }

        // Runs inside the non-elevated `--console-host` helper process: connects
        // to the three named pipes created by MiniExplorerForm, starts cmd.exe
        // under this standard user token, and pumps raw stdio bytes until the
        // pipes close or cmd.exe exits.
        public static bool RunConsoleHost(string pipePrefix, string workDirArg)
        {
            if (!IsValidConsolePipePrefix(pipePrefix))
                return false;

            string workDir = null;
            if (!string.IsNullOrEmpty(workDirArg) && workDirArg != "-")
            {
                try { workDir = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(workDirArg)); }
                catch { workDir = null; }
            }

            NamedPipeClientStream pipeIn = null;
            NamedPipeClientStream pipeOut = null;
            NamedPipeClientStream pipeErr = null;
            System.Diagnostics.Process proc = null;
            var procExitedEvent = new ManualResetEvent(false);
            try
            {
                // pipeIn is asynchronous so natural cmd.exe exit unblocks the
                // reader immediately instead of hanging in synchronous ReadFile.
                pipeIn = new NamedPipeClientStream(".", pipePrefix + "_in", PipeDirection.In, PipeOptions.Asynchronous);
                pipeOut = new NamedPipeClientStream(".", pipePrefix + "_out", PipeDirection.Out);
                pipeErr = new NamedPipeClientStream(".", pipePrefix + "_err", PipeDirection.Out);
                pipeIn.Connect(5000);
                pipeOut.Connect(5000);
                pipeErr.Connect(5000);

                string cmdExe = "cmd.exe";
                try
                {
                    string sysCmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                    if (File.Exists(sysCmd)) cmdExe = sysCmd;
                }
                catch { }
                var psi = new System.Diagnostics.ProcessStartInfo(cmdExe);
                psi.UseShellExecute = false;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                try { if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir)) psi.WorkingDirectory = workDir; } catch { }

                proc = new System.Diagnostics.Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;
                proc.Exited += delegate
                {
                    try { procExitedEvent.Set(); } catch { }
                };
                proc.Start();

                var pOutRef = pipeOut;
                var pErrRef = pipeErr;
                var stdOut = proc.StandardOutput.BaseStream;
                var stdErr = proc.StandardError.BaseStream;
                var tOut = new Thread(delegate() { PumpStream(stdOut, pOutRef, true); });
                tOut.IsBackground = true;
                tOut.Start();
                var tErr = new Thread(delegate() { PumpStream(stdErr, pErrRef, true); });
                tErr.IsBackground = true;
                tErr.Start();

                var stdIn = proc.StandardInput.BaseStream;
                PumpPipeInToStream(pipeIn, stdIn, procExitedEvent);

                bool exited = procExitedEvent.WaitOne(0);
                if (!exited)
                {
                    try { if (!proc.HasExited) proc.Kill(); } catch { }
                }
                try { proc.WaitForExit(1000); } catch { }
                try { tOut.Join(500); } catch { }
                try { tErr.Join(500); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.RunConsoleHost", ex);
                return false;
            }
            finally
            {
                try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
                try { if (proc != null) proc.Dispose(); } catch { }
                try { if (pipeIn != null) pipeIn.Dispose(); } catch { }
                try { if (pipeOut != null) pipeOut.Dispose(); } catch { }
                try { if (pipeErr != null) pipeErr.Dispose(); } catch { }
                try { procExitedEvent.Dispose(); } catch { }
            }
        }

        private static void PumpPipeInToStream(NamedPipeClientStream src, Stream dst, ManualResetEvent stopEvent)
        {
            byte[] buf = new byte[4096];
            try
            {
                while (!stopEvent.WaitOne(0))
                {
                    IAsyncResult ar = src.BeginRead(buf, 0, buf.Length, null, null);
                    int which = WaitHandle.WaitAny(new WaitHandle[] { ar.AsyncWaitHandle, stopEvent });
                    if (which == 1) break; // cmd.exe exited naturally
                    int n = src.EndRead(ar);
                    if (n <= 0) break;     // parent closed pipe
                    dst.Write(buf, 0, n);
                    dst.Flush();
                }
            }
            catch { }
        }

        private static void PumpStream(Stream src, Stream dst, bool disposeDst)
        {
            byte[] buf = new byte[4096];
            try
            {
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n);
                    dst.Flush();
                }
            }
            catch { }
            finally
            {
                if (disposeDst)
                {
                    try { dst.Flush(); } catch { }
                    try { dst.Dispose(); } catch { }
                }
            }
        }
    }

    // Allows drag-and-drop from non-elevated Explorer into an elevated Tilettes
    // window. OLE DragDrop (AllowDrop = true) is hard-blocked by Windows UIPI
    // across integrity levels; legacy WM_DROPFILES unblocked via
    // ChangeWindowMessageFilterEx works across Medium -> High integrity.
    public sealed class ElevatedDropTarget : System.Windows.Forms.NativeWindow
    {
        private const int WM_DROPFILES = 0x0233;
        private const uint WM_COPYDATA = 0x004A;
        private const uint WM_COPYGLOBALDATA = 0x0049;
        private const uint MSGFLT_ALLOW = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint message, uint action, IntPtr pChangeFilterStruct);

        [DllImport("shell32.dll")]
        private static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint DragQueryFile(IntPtr hDrop, uint iFile, System.Text.StringBuilder lpszFile, int cch);

        [DllImport("shell32.dll")]
        private static extern bool DragQueryPoint(IntPtr hDrop, out POINT lppt);

        [DllImport("shell32.dll")]
        private static extern void DragFinish(IntPtr hDrop);

        private readonly System.Windows.Forms.Control control;
        private readonly Action<string[], System.Drawing.Point> onDrop;

        private ElevatedDropTarget(System.Windows.Forms.Control ctrl, Action<string[], System.Drawing.Point> onFilesDropped)
        {
            control = ctrl;
            onDrop = onFilesDropped;
            control.HandleCreated += OnHandleCreated;
            control.HandleDestroyed += OnHandleDestroyed;
            control.Disposed += OnDisposed;
            if (control.IsHandleCreated)
                AttachHandle(control.Handle);
        }

        public static void Attach(System.Windows.Forms.Control ctrl, Action<string[], System.Drawing.Point> onFilesDropped)
        {
            if (ctrl == null || onFilesDropped == null) return;
            new ElevatedDropTarget(ctrl, onFilesDropped);
        }

        private static void AllowDropMessages(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                ChangeWindowMessageFilterEx(hwnd, (uint)WM_DROPFILES, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(hwnd, WM_COPYDATA, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(hwnd, WM_COPYGLOBALDATA, MSGFLT_ALLOW, IntPtr.Zero);
            }
            catch { }
        }

        private void AttachHandle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                AllowDropMessages(hwnd);
                var top = control.FindForm();
                if (top != null && top.IsHandleCreated)
                    AllowDropMessages(top.Handle);
                DragAcceptFiles(hwnd, true);
                if (this.Handle != hwnd)
                {
                    if (this.Handle != IntPtr.Zero) this.ReleaseHandle();
                    this.AssignHandle(hwnd);
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("ElevatedDropTarget.AttachHandle", ex);
            }
        }

        private void OnHandleCreated(object sender, EventArgs e)
        {
            AttachHandle(control.Handle);
        }

        private void OnHandleDestroyed(object sender, EventArgs e)
        {
            try
            {
                if (this.Handle != IntPtr.Zero)
                {
                    DragAcceptFiles(this.Handle, false);
                    this.ReleaseHandle();
                }
            }
            catch { }
        }

        private void OnDisposed(object sender, EventArgs e)
        {
            try
            {
                control.HandleCreated -= OnHandleCreated;
                control.HandleDestroyed -= OnHandleDestroyed;
                control.Disposed -= OnDisposed;
                if (this.Handle != IntPtr.Zero)
                {
                    DragAcceptFiles(this.Handle, false);
                    this.ReleaseHandle();
                }
            }
            catch { }
        }

        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == WM_DROPFILES)
            {
                HandleDrop(m.WParam);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private void HandleDrop(IntPtr hDrop)
        {
            if (hDrop == IntPtr.Zero) return;
            string[] files = null;
            System.Drawing.Point screenPt = System.Windows.Forms.Cursor.Position;
            try
            {
                uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
                if (count > 0 && count != 0xFFFFFFFF)
                {
                    var list = new System.Collections.Generic.List<string>((int)count);
                    for (uint i = 0; i < count; i++)
                    {
                        uint len = DragQueryFile(hDrop, i, null, 0);
                        var sb = new System.Text.StringBuilder((int)len + 2);
                        if (DragQueryFile(hDrop, i, sb, sb.Capacity) > 0)
                        {
                            string p = sb.ToString();
                            if (!string.IsNullOrEmpty(p)) list.Add(p);
                        }
                    }
                    files = list.ToArray();
                }
                POINT pt;
                if (DragQueryPoint(hDrop, out pt) && !control.IsDisposed && control.IsHandleCreated)
                    screenPt = control.PointToScreen(new System.Drawing.Point(pt.X, pt.Y));
            }
            catch (Exception ex)
            {
                AppLog.Write("ElevatedDropTarget.HandleDrop", ex);
            }
            finally
            {
                try { DragFinish(hDrop); } catch { }
            }

            if (files != null && files.Length > 0)
            {
                try { onDrop(files, screenPt); }
                catch (Exception ex) { AppLog.Write("ElevatedDropTarget.onDrop", ex); }
            }
        }
    }

    internal static class GdiRegion
    {
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        // Region.FromHrgn copies the Win32 HRGN without taking ownership, so the
        // native handle must be deleted immediately and any previous Region disposed.
        internal static void ApplyRoundRect(System.Windows.Forms.Control control, int cornerW, int cornerH)
        {
            if (control == null || control.Width <= 0 || control.Height <= 0) return;
            IntPtr hrgn = CreateRoundRectRgn(0, 0, control.Width, control.Height, cornerW, cornerH);
            if (hrgn == IntPtr.Zero) return;
            System.Drawing.Region next = null;
            try
            {
                next = System.Drawing.Region.FromHrgn(hrgn);
            }
            finally
            {
                DeleteObject(hrgn);
            }
            System.Drawing.Region old = control.Region;
            try
            {
                control.Region = next;
            }
            catch
            {
                if (next != null) next.Dispose();
                throw;
            }
            if (old != null) old.Dispose();
        }
    }
}
