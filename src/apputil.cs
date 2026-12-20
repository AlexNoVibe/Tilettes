using System;
using System.Runtime.InteropServices;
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

        public static bool IsElevated()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var p = new System.Security.Principal.WindowsPrincipal(id);
                    return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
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

        private static bool ApplyScheduledTask(bool enabled, bool minimized, bool highest)
        {
            Type serviceType = Type.GetTypeFromProgID("Schedule.Service");
            if (serviceType == null) return false;

            dynamic service = Activator.CreateInstance(serviceType);
            try
            {
                service.Connect();
                dynamic folder = service.GetFolder("\\");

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

                dynamic td = service.NewTask(0);
                td.RegistrationInfo.Description = "Tilettes immediate autostart";

                if (!string.IsNullOrEmpty(userId))
                    td.Principal.UserId = userId;
                td.Principal.LogonType = TaskLogonInteractiveToken;
                td.Principal.RunLevel = highest ? TaskRunLevelHighest : TaskRunLevelLua;

                td.Settings.Enabled = true;
                td.Settings.DisallowStartIfOnBatteries = false;
                td.Settings.StopIfGoingOnBatteries = false;
                td.Settings.ExecutionTimeLimit = "PT0S";
                td.Settings.StartWhenAvailable = true;
                td.Settings.AllowDemandStart = true;
                td.Settings.MultipleInstances = TaskInstancesIgnoreNew;
                td.Settings.Hidden = false;
                td.Settings.Priority = TaskPriorityAboveNormal;

                dynamic trigger = td.Triggers.Create(TaskTriggerLogon);
                trigger.Enabled = true;
                trigger.Delay = "PT0S";
                if (!string.IsNullOrEmpty(userId))
                    trigger.UserId = userId;

                dynamic action = td.Actions.Create(TaskActionExec);
                action.Path = exe;
                action.Arguments = args;
                action.WorkingDirectory = workDir;

                folder.RegisterTaskDefinition(
                    ValueName,
                    td,
                    TaskCreateOrUpdate,
                    null,
                    null,
                    TaskLogonInteractiveToken,
                    null);
                AppLog.Write("AutoStart: TaskScheduler task registered (priority=" + TaskPriorityAboveNormal + ")");
                return true;
            }
            finally
            {
                try { Marshal.FinalReleaseComObject(service); } catch { }
            }
        }

        private static bool IsTaskUpToDate(dynamic folder, string taskName, string exe, string args, string workDir, string userId, bool requireHighest)
        {
            try
            {
                dynamic task = folder.GetTask(taskName);
                if (task == null || !(bool)task.Enabled) return false;

                dynamic def = task.Definition;
                int runLevel = (int)def.Principal.RunLevel;
                if (requireHighest && runLevel != TaskRunLevelHighest) return false;
                if (!requireHighest && runLevel == TaskRunLevelHighest)
                {
                    // Preserve an already-installed elevated task unless path/args/priority changed;
                    // a non-elevated process cannot overwrite a Highest task anyway.
                    if ((int)def.Triggers.Count == 1 && (int)def.Actions.Count == 1)
                    {
                        dynamic a0 = def.Actions[1];
                        if (string.Equals((string)(a0.Path ?? ""), exe, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals((string)(a0.Arguments ?? ""), args, StringComparison.Ordinal))
                            return true;
                    }
                }
                if ((int)def.Triggers.Count != 1 || (int)def.Actions.Count != 1) return false;

                dynamic trigger = def.Triggers[1];
                if ((int)trigger.Type != TaskTriggerLogon || !(bool)trigger.Enabled) return false;
                string delay = (string)trigger.Delay;
                if (!string.IsNullOrEmpty(delay) && !string.Equals(delay, "PT0S", StringComparison.OrdinalIgnoreCase)) return false;
                string trigUser = (string)(trigger.UserId ?? "");
                if (!string.IsNullOrEmpty(userId) && !string.Equals(trigUser, userId, StringComparison.OrdinalIgnoreCase))
                    return false;

                dynamic settings = def.Settings;
                if ((bool)settings.DisallowStartIfOnBatteries || (bool)settings.StopIfGoingOnBatteries) return false;
                if ((int)settings.Priority != TaskPriorityAboveNormal) return false;
                if (!string.Equals((string)(settings.ExecutionTimeLimit ?? ""), "PT0S", StringComparison.OrdinalIgnoreCase))
                    return false;

                dynamic action = def.Actions[1];
                if ((int)action.Type != TaskActionExec) return false;
                if (!string.Equals((string)(action.Path ?? ""), exe, StringComparison.OrdinalIgnoreCase)) return false;
                if (!string.Equals((string)(action.Arguments ?? ""), args, StringComparison.Ordinal)) return false;
                if (!string.Equals((string)(action.WorkingDirectory ?? ""), workDir, StringComparison.OrdinalIgnoreCase)) return false;

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void DeleteTaskIfExists(dynamic folder, string taskName)
        {
            try { folder.DeleteTask(taskName, 0); }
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
        public const string AppVersion = "1.4.0";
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
    // When Tilettes runs elevated (e.g. via the admin autostart task), routes
    // launches through the desktop explorer.exe shell (IShellDispatch2.ShellExecute)
    // so child processes inherit the non-elevated user token, and an explicit
    // "runas" verb still triggers a normal UAC prompt.
    public static class ShellLauncher
    {
        private static readonly Guid ClsidShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private const int SwcDesktop = 8;
        private const int SwfoNeedDispatch = 1;
        private const int SwShowNormal = 1;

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

            if (TryShellExecuteViaDesktop(psi))
                return;

            AppLog.Write("ShellLauncher: desktop shell unavailable, falling back to Process.Start for " + (psi.FileName ?? ""));
            using (System.Diagnostics.Process.Start(psi)) { }
        }

        private static bool TryShellExecuteViaDesktop(System.Diagnostics.ProcessStartInfo psi)
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                return TryShellExecuteViaDesktopCore(psi);

            bool ok = false;
            var t = new Thread(delegate() { ok = TryShellExecuteViaDesktopCore(psi); });
            t.IsBackground = true;
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(5000);
            return ok;
        }

        private static bool TryShellExecuteViaDesktopCore(System.Diagnostics.ProcessStartInfo psi)
        {
            object swObj = null, desktopObj = null, docObj = null, shellObj = null;
            try
            {
                Type swType = Type.GetTypeFromCLSID(ClsidShellWindows);
                if (swType == null) return false;
                swObj = Activator.CreateInstance(swType);
                dynamic sw = swObj;
                int hwnd = 0;
                desktopObj = sw.FindWindowSW(null, null, SwcDesktop, out hwnd, SwfoNeedDispatch);
                if (desktopObj == null) return false;
                dynamic desktop = desktopObj;
                docObj = desktop.Document;
                if (docObj == null) return false;
                dynamic doc = docObj;
                shellObj = doc.Application;
                if (shellObj == null) return false;
                dynamic shell = shellObj;
                shell.ShellExecute(
                    psi.FileName ?? "",
                    psi.Arguments ?? "",
                    psi.WorkingDirectory ?? "",
                    psi.Verb ?? "",
                    SwShowNormal);
                return true;
            }
            catch (COMException cex)
            {
                // 0x800704C7 = ERROR_CANCELLED ("No" in UAC prompt): treat as handled so we
                // never fall back to an elevated Process.Start when the user declined UAC.
                if (cex.ErrorCode == unchecked((int)0x800704C7)) return true;
                AppLog.Write("ShellLauncher.TryShellExecuteViaDesktop", cex);
                return false;
            }
            catch (Exception ex)
            {
                AppLog.Write("ShellLauncher.TryShellExecuteViaDesktop", ex);
                return false;
            }
            finally
            {
                ReleaseCom(shellObj);
                ReleaseCom(docObj);
                ReleaseCom(desktopObj);
                ReleaseCom(swObj);
            }
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }
    }
}
