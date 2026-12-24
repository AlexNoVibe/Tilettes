using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WinPanel
{
    // Tiny append-only log next to the exe. Every subsystem writes failures here
    // instead of staying silent, so problems can be diagnosed after the fact.
    // All operations are best-effort: logging must never crash the app.
    public static class AppLog
    {
        private struct LogEntry
        {
            public string TargetPath;
            public string Line;
        }

        private static readonly object Gate = new object();
        private static readonly object WriteGate = new object();
        private static readonly Queue<LogEntry> Pending = new Queue<LogEntry>();
        private static Thread writerThread;
        private static int inFlightBatches;
        private static string path;
        private static bool tried;
        internal static string OverridePath { get; set; }

        // Approximate file length cache per target path to avoid FileInfo on every write.
        private static string cachedLenPath;
        private static long cachedLen = -1;
        private const long MaxLogBytes = 512 * 1024;

        public static string FilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(OverridePath)) return OverridePath;
                if (!tried)
                {
                    tried = true;
                    try { path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log.txt"); }
                    catch { path = null; }
                }
                return path;
            }
        }

        // Identical-message collapsing state (see Write).
        private static string lastMsg;
        private static DateTime lastMsgUtc;
        private static int lastMsgSkipped;

        public static void Write(string message)
        {
            try
            {
                string p = FilePath;
                if (string.IsNullOrEmpty(p)) return;
                lock (Gate)
                {
                    // A recurring error (e.g. a paint exception firing every frame)
                    // would otherwise pay a file open/close per entry and flood
                    // log.txt. Collapse identical messages inside a 10 s window.
                    DateTime now = DateTime.UtcNow;
                    if (message == lastMsg && (now - lastMsgUtc).TotalSeconds < 10)
                    {
                        lastMsgSkipped++;
                        return;
                    }
                    string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    if (lastMsgSkipped > 0)
                    {
                        Pending.Enqueue(new LogEntry
                        {
                            TargetPath = p,
                            Line = "[" + ts + "] (the previous message repeated " + lastMsgSkipped + " more times, suppressed)"
                        });
                        lastMsgSkipped = 0;
                    }
                    lastMsg = message;
                    lastMsgUtc = now;
                    Pending.Enqueue(new LogEntry
                    {
                        TargetPath = p,
                        Line = "[" + ts + "] " + (message ?? "")
                    });
                    if (writerThread == null)
                    {
                        writerThread = new Thread(WriterLoop);
                        writerThread.IsBackground = true;
                        writerThread.Name = "AppLogWriter";
                        writerThread.Start();
                    }
                    Monitor.PulseAll(Gate);
                }
            }
            catch { }
        }

        // Synchronously drains all queued and in-flight entries to disk (used on exit/crash).
        public static void Flush()
        {
            try
            {
                lock (Gate)
                {
                    string p = FilePath;
                    if (lastMsgSkipped > 0 && !string.IsNullOrEmpty(p))
                    {
                        string ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        Pending.Enqueue(new LogEntry
                        {
                            TargetPath = p,
                            Line = "[" + ts + "] (the previous message repeated " + lastMsgSkipped + " more times, suppressed)"
                        });
                        lastMsgSkipped = 0;
                    }
                    if (Pending.Count > 0) Monitor.PulseAll(Gate);
                }
                DrainNow();
                // Wait briefly for any batch already dequeued by the background writer.
                int deadline = unchecked(Environment.TickCount + 2000);
                lock (Gate)
                {
                    while (Pending.Count > 0 || inFlightBatches > 0)
                    {
                        int rem = unchecked(deadline - Environment.TickCount);
                        if (rem <= 0) break;
                        Monitor.Wait(Gate, Math.Min(rem, 100));
                    }
                }
            }
            catch { }
        }

        private static void WriterLoop()
        {
            while (true)
            {
                List<LogEntry> batch = null;
                lock (Gate)
                {
                    while (Pending.Count == 0)
                    {
                        Monitor.Wait(Gate);
                    }
                    batch = new List<LogEntry>(Pending.Count);
                    while (Pending.Count > 0) batch.Add(Pending.Dequeue());
                    inFlightBatches++;
                }
                try { WriteBatch(batch); }
                finally
                {
                    lock (Gate)
                    {
                        inFlightBatches--;
                        Monitor.PulseAll(Gate);
                    }
                }
            }
        }

        private static void DrainNow()
        {
            while (true)
            {
                List<LogEntry> batch;
                lock (Gate)
                {
                    if (Pending.Count == 0) return;
                    batch = new List<LogEntry>(Pending.Count);
                    while (Pending.Count > 0) batch.Add(Pending.Dequeue());
                    inFlightBatches++;
                }
                try { WriteBatch(batch); }
                finally
                {
                    lock (Gate)
                    {
                        inFlightBatches--;
                        Monitor.PulseAll(Gate);
                    }
                }
            }
        }

        private static void WriteBatch(List<LogEntry> batch)
        {
            if (batch == null || batch.Count == 0) return;
            lock (WriteGate)
            {
                int i = 0;
                while (i < batch.Count)
                {
                    string target = batch[i].TargetPath;
                    var sb = new StringBuilder();
                    while (i < batch.Count && string.Equals(batch[i].TargetPath, target, StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append(batch[i].Line).Append(Environment.NewLine);
                        i++;
                    }
                    string payload = sb.ToString();
                    // Keep the log bounded: start a fresh file past ~512 KB.
                    try
                    {
                        if (!string.Equals(cachedLenPath, target, StringComparison.OrdinalIgnoreCase) || cachedLen < 0)
                        {
                            cachedLenPath = target;
                            var fi = new FileInfo(target);
                            cachedLen = fi.Exists ? fi.Length : 0;
                        }
                        if (cachedLen > MaxLogBytes)
                        {
                            try { File.Delete(target); } catch { }
                            cachedLen = 0;
                        }
                    }
                    catch { }
                    if (AppendResilient(target, payload))
                    {
                        cachedLen += Encoding.UTF8.GetByteCount(payload);
                    }
                }
            }
        }

        private static string fallbackNoted;

        // Appends text chunk (already newline-terminated); when the primary log is
        // locked or read-only, clears the attribute and retries, then falls back to
        // log2.txt with the reason recorded — diagnostics must never vanish silently.
        private static bool AppendResilient(string p, string text)
        {
            try
            {
                File.AppendAllText(p, text, Encoding.UTF8);
                return true;
            }
            catch { }
            try
            {
                var fi = new FileInfo(p);
                if (fi.Exists && (fi.Attributes & FileAttributes.ReadOnly) != 0)
                    fi.Attributes = FileAttributes.Normal;
            }
            catch { }
            try
            {
                File.AppendAllText(p, text, Encoding.UTF8);
                return true;
            }
            catch { }
            try
            {
                string fb = Path.Combine(Path.GetDirectoryName(p), "log2.txt");
                if (fallbackNoted != p)
                {
                    fallbackNoted = p;
                    File.AppendAllText(fb, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] primary log.txt is locked or read-only — writing diagnostics here" + Environment.NewLine, Encoding.UTF8);
                }
                File.AppendAllText(fb, text, Encoding.UTF8);
            }
            catch { }
            return false;
        }

        public static void Write(string tag, Exception ex)
        {
            Write(tag + ": " + (ex == null ? "?" : ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace));
        }

        // Installs the global safety nets. Any exception that escapes a UI or
        // thread-pool handler is logged and shown once; the app keeps running.
        public static void InstallGlobalHandlers()
        {
            try
            {
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    Write("UI exception", e.Exception);
                    Flush();
                    try { MessageBox.Show(Loc.S("An error occurred but Tilettes keeps running.", "Произошла ошибка, но Плиточки продолжают работать.") + "\n\n" + e.Exception.Message, Loc.S("Tilettes", "Плиточки"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                    catch { }
                };
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            }
            catch { }
            try
            {
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    var ex = e.ExceptionObject as Exception;
                    Write("Unhandled exception", ex);
                    Flush();
                };
            }
            catch { }
        }
    }
}
