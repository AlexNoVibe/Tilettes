using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WinPanel
{
    public static class IconExtractor
    {
        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_SMALLICON = 0x000000001;
        private const uint SHGFI_SYSICONINDEX = 0x000040000;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("shell32.dll", EntryPoint = "#727")]
        private static extern int SHGetImageList(int iImageList, ref Guid riid, out IntPtr ppv);

        [DllImport("comctl32.dll", SetLastError = true)]
        private static extern IntPtr ImageList_GetIcon(IntPtr himl, int i, uint flags);

        private static readonly Guid IID_IImageList = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");

        private const int SHIL_JUMBO = 4;
        private const int SHIL_EXTRALARGE = 2;
        private const int ILD_TRANSPARENT = 1;

        // Session icon cache. Shell extraction is expensive (SHGetFileInfo + jumbo
        // image list + a full-pixel transparency scan) and every panel rebuild used
        // to ask for the same icons again. Results are stored by path and handed out
        // as clones: callers own and dispose their copy, the cached original is
        // never disposed. Stale icons are possible if a file's icon is changed
        // externally mid-session - an app restart refreshes them.
        // Session icon cache with LRU order and both count and byte budgets.
        // Background callers (CacheGet / GetIconAuto / LoadAny) still receive
        // owned clones so GDI+ never draws the same Bitmap on two threads.
        // UI callers may use TryAcquireCached* + ReleaseImage to share the
        // master Bitmap across live tiles with zero clone allocations.
        private class CacheEntry
        {
            public Image Img;
            public long Bytes;
            public LinkedListNode<string> Node;
        }

        private static readonly object CacheGate = new object();
        private static readonly Dictionary<string, CacheEntry> IconCache = new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> IconCacheLru = new LinkedList<string>();
        private static readonly Dictionary<Image, int> SharedRefCounts = new Dictionary<Image, int>();
        private static long iconCacheBytes;
        private const int IconCacheCap = 768;
        internal const long IconCacheMaxBytes = 12L * 1024 * 1024;

        internal static long EstimateImageBytes(Image img)
        {
            if (img == null) return 0;
            try { return (long)Math.Max(1, img.Width) * Math.Max(1, img.Height) * 4L; }
            catch { return 0; }
        }

        internal static int IconCacheCount { get { lock (CacheGate) { return IconCache.Count; } } }
        internal static long IconCacheBytes { get { lock (CacheGate) { return iconCacheBytes; } } }

        // Must be called under CacheGate.
        private static void TouchLruLocked(CacheEntry e)
        {
            if (e.Node != null && e.Node.List == IconCacheLru)
            {
                IconCacheLru.Remove(e.Node);
                IconCacheLru.AddLast(e.Node);
            }
        }

        // Must be called under CacheGate.
        private static void DecrementSharedLocked(Image img, List<Image> toDispose)
        {
            if (img == null) return;
            int refs;
            if (!SharedRefCounts.TryGetValue(img, out refs))
            {
                toDispose.Add(img);
                return;
            }
            if (refs <= 1)
            {
                SharedRefCounts.Remove(img);
                toDispose.Add(img);
            }
            else
            {
                SharedRefCounts[img] = refs - 1;
            }
        }

        private static void DisposeAll(List<Image> list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                try { list[i].Dispose(); } catch { }
            }
        }

        // Releases an image returned by TryAcquireCached* (shared master) or any
        // ordinary owned Bitmap. Safe for null and non-shared images.
        public static void ReleaseImage(Image img)
        {
            if (img == null) return;
            List<Image> toDispose = null;
            lock (CacheGate)
            {
                int refs;
                if (!SharedRefCounts.TryGetValue(img, out refs))
                {
                    // Not tracked as shared - dispose outside the lock.
                    toDispose = new List<Image>(1) { img };
                }
                else if (refs <= 1)
                {
                    SharedRefCounts.Remove(img);
                    toDispose = new List<Image>(1) { img };
                }
                else
                {
                    SharedRefCounts[img] = refs - 1;
                }
            }
            DisposeAll(toDispose);
        }

        // Registers an externally held shared image (e.g. a cached fail icon) so
        // ReleaseImage never disposes it while still registered.
        internal static void RegisterSharedImage(Image img)
        {
            if (img == null) return;
            lock (CacheGate)
            {
                int refs;
                if (SharedRefCounts.TryGetValue(img, out refs))
                    SharedRefCounts[img] = refs + 1;
                else
                    SharedRefCounts[img] = 1;
            }
        }

        // Increments the ref-count of a registered shared image and returns it.
        internal static Image AcquireSharedImage(Image img)
        {
            if (img == null) return null;
            lock (CacheGate)
            {
                int refs;
                if (SharedRefCounts.TryGetValue(img, out refs))
                    SharedRefCounts[img] = refs + 1;
                else
                    SharedRefCounts[img] = 2;
                return img;
            }
        }

        // Clones a possibly-shared image under CacheGate so it cannot race with UI DrawFitShared.
        internal static Image CloneSharedSafe(Image img)
        {
            if (img == null) return null;
            lock (CacheGate)
            {
                return (Image)img.Clone();
            }
        }

        // Draws an image, holding CacheGate when it is tracked as shared so background
        // Bitmap.Clone() calls never collide with UI Graphics.DrawImage() on the same Bitmap.
        internal static void DrawFitShared(Graphics g, Image img, Rectangle dest, bool fastScale)
        {
            if (img == null) return;
            lock (CacheGate)
            {
                DrawFit(g, img, dest, fastScale);
            }
        }

        // Releases a cache-side reference to a shared image (returns true if caller should dispose it).
        internal static bool ReleaseSharedAndCheckDispose(Image img)
        {
            if (img == null) return false;
            lock (CacheGate)
            {
                int refs;
                if (!SharedRefCounts.TryGetValue(img, out refs)) return true;
                if (refs <= 1)
                {
                    SharedRefCounts.Remove(img);
                    return true;
                }
                SharedRefCounts[img] = refs - 1;
                return false;
            }
        }

        private static Image CacheGet(string key)
        {
            Image dead = null;
            lock (CacheGate)
            {
                CacheEntry hit;
                if (!IconCache.TryGetValue(key, out hit)) return null;
                TouchLruLocked(hit);
                try { return (Image)hit.Img.Clone(); }
                catch
                {
                    IconCache.Remove(key);
                    iconCacheBytes -= hit.Bytes;
                    if (hit.Node != null && hit.Node.List == IconCacheLru) IconCacheLru.Remove(hit.Node);
                    var tmp = new List<Image>(1);
                    DecrementSharedLocked(hit.Img, tmp);
                    if (tmp.Count > 0) dead = tmp[0];
                }
            }
            if (dead != null) { try { dead.Dispose(); } catch { } }
            return null;
        }

        private static Image CacheAcquire(string key)
        {
            lock (CacheGate)
            {
                CacheEntry hit;
                if (!IconCache.TryGetValue(key, out hit) || hit.Img == null) return null;
                TouchLruLocked(hit);
                int refs;
                if (SharedRefCounts.TryGetValue(hit.Img, out refs))
                    SharedRefCounts[hit.Img] = refs + 1;
                else
                    SharedRefCounts[hit.Img] = 2; // 1 for cache + 1 for caller
                return hit.Img;
            }
        }

        private static Image CachePut(string key, Image img, bool acquireForCaller, bool cloneForCaller)
        {
            if (img == null) return null;
            long bytes = EstimateImageBytes(img);
            List<Image> toDispose = null;
            Image result = null;
            lock (CacheGate)
            {
                CacheEntry old;
                if (IconCache.TryGetValue(key, out old))
                {
                    iconCacheBytes -= old.Bytes;
                    if (old.Node != null && old.Node.List == IconCacheLru) IconCacheLru.Remove(old.Node);
                    if (!ReferenceEquals(old.Img, img))
                    {
                        if (toDispose == null) toDispose = new List<Image>();
                        DecrementSharedLocked(old.Img, toDispose);
                    }
                }
                var node = IconCacheLru.AddLast(key);
                var entry = new CacheEntry { Img = img, Bytes = bytes, Node = node };
                IconCache[key] = entry;
                iconCacheBytes += bytes;
                if (old != null && ReferenceEquals(old.Img, img))
                {
                    if (acquireForCaller)
                    {
                        int cur;
                        SharedRefCounts[img] = SharedRefCounts.TryGetValue(img, out cur) ? cur + 1 : 2;
                    }
                }
                else
                {
                    SharedRefCounts[img] = acquireForCaller ? 2 : 1;
                }

                if (cloneForCaller)
                {
                    try { result = (Image)img.Clone(); }
                    catch { result = null; }
                }
                else if (acquireForCaller)
                {
                    result = img;
                }

                while ((IconCache.Count > IconCacheCap || iconCacheBytes > IconCacheMaxBytes) && IconCacheLru.Count > 1)
                {
                    string staleKey = IconCacheLru.First.Value;
                    IconCacheLru.RemoveFirst();
                    CacheEntry stale;
                    if (IconCache.TryGetValue(staleKey, out stale))
                    {
                        IconCache.Remove(staleKey);
                        iconCacheBytes -= stale.Bytes;
                        if (toDispose == null) toDispose = new List<Image>();
                        DecrementSharedLocked(stale.Img, toDispose);
                    }
                }
            }
            DisposeAll(toDispose);
            return result;
        }

        private static Image CachePut(string key, Image img, bool acquireForCaller)
        {
            return CachePut(key, img, acquireForCaller, false);
        }

        private static Image CachePutAndClone(string key, Image img)
        {
            return CachePut(key, img, false, true);
        }

        private static void CachePut(string key, Image img)
        {
            CachePut(key, img, false, false);
        }

        // Clears only the in-memory session cache (leaves persistent iconcache\ PNGs untouched).
        internal static void ClearSessionCacheOnly()
        {
            List<Image> toDispose;
            lock (CacheGate)
            {
                toDispose = new List<Image>(IconCache.Count);
                foreach (var e in IconCache.Values)
                {
                    if (e != null && e.Img != null) DecrementSharedLocked(e.Img, toDispose);
                }
                IconCache.Clear();
                IconCacheLru.Clear();
                iconCacheBytes = 0;
            }
            DisposeAll(toDispose);
        }

        // ---------- persistent disk cache ----------
        // Extracted icons are saved as PNG files in iconcache\ next to the exe.
        // The file name hashes the path, the size flag and the source file's mtime,
        // so changing an icon externally invalidates its entry automatically
        // (folder, shell: and NETWORK paths have no mtime component - a stat on a
        // share can block for the SMB timeout, so it is never done for them).
        private static readonly string IconCacheDir = BuildIconCacheDir();
        private static int diskCleanupDone;
        private static int diskDirCreated;
        private static readonly object DiskIndexGate = new object();
        private static HashSet<string> diskCacheIndex; // lowercase file names ("<md5>.png")

        private static HashSet<string> EnsureDiskCacheIndex()
        {
            var idx = diskCacheIndex;
            if (idx != null) return idx;
            lock (DiskIndexGate)
            {
                if (diskCacheIndex != null) return diskCacheIndex;
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool ok = false;
                try
                {
                    if (!string.IsNullOrEmpty(IconCacheDir))
                    {
                        if (Directory.Exists(IconCacheDir))
                        {
                            System.Threading.Interlocked.Exchange(ref diskDirCreated, 1);
                            foreach (string p in Directory.EnumerateFiles(IconCacheDir, "*.png"))
                            {
                                string name = Path.GetFileName(p);
                                if (!string.IsNullOrEmpty(name)) set.Add(name);
                            }
                        }
                        ok = true;
                    }
                }
                catch { }
                // Latch only on a clean scan; a transient I/O error must not disable disk reads for the session.
                if (ok) diskCacheIndex = set;
                return set;
            }
        }

        private static bool DiskIndexContains(string file)
        {
            if (string.IsNullOrEmpty(file)) return false;
            string name = Path.GetFileName(file);
            if (string.IsNullOrEmpty(name)) return false;
            var set = EnsureDiskCacheIndex();
            lock (DiskIndexGate) { return set.Contains(name); }
        }

        private static void DiskIndexAdd(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            string name = Path.GetFileName(file);
            if (string.IsNullOrEmpty(name)) return;
            var set = EnsureDiskCacheIndex();
            lock (DiskIndexGate) { set.Add(name); }
        }

        private static void DiskIndexRemove(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            string name = Path.GetFileName(file);
            if (string.IsNullOrEmpty(name)) return;
            var set = diskCacheIndex;
            if (set == null) return;
            lock (DiskIndexGate) { set.Remove(name); }
        }

        private static int DiskIndexCount()
        {
            var set = EnsureDiskCacheIndex();
            lock (DiskIndexGate) { return set.Count; }
        }

        private static void DiskIndexClear()
        {
            lock (DiskIndexGate)
            {
                if (diskCacheIndex != null) diskCacheIndex.Clear();
                else diskCacheIndex = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        // UNC paths and network-mapped drives. Local-only checks (no I/O), safe to
        // call on the UI thread: callers send such paths to worker threads because
        // any shell/stat call on them can block for the network timeout.
        // Drive types are memoized per letter (refreshed at most once a minute):
        // GetDriveType is cheap, but panel rebuilds ask it hundreds of times.
        private static readonly object DriveTypeGate = new object();
        private static readonly Dictionary<string, KeyValuePair<DriveType, int>> DriveTypeMemo =
            new Dictionary<string, KeyValuePair<DriveType, int>>(StringComparer.OrdinalIgnoreCase);
        private const int DriveTypeMemoTtlMs = 60000;

        internal static bool IsNetworkPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
                if (path.Length < 2 || path[1] != ':') return false;
                string root = path.Substring(0, 3);
                int now = Environment.TickCount;
                lock (DriveTypeGate)
                {
                    KeyValuePair<DriveType, int> memo;
                    if (DriveTypeMemo.TryGetValue(root, out memo))
                    {
                        if (unchecked(now - memo.Value) < DriveTypeMemoTtlMs)
                            return memo.Key == DriveType.Network;
                        // TTL expired: answer from the last known type instead
                        // of re-probing on the caller's thread. The refresh
                        // below runs off-thread, because a mapped drive that
                        // went offline makes DriveInfo.DriveType wait for the
                        // redirector timeout - seconds - and this call sits in
                        // rebuilds on the UI thread. Until the refresh lands
                        // the stale answer is served, the same one the
                        // blocking variant would have re-confirmed.
                        QueueDriveTypeRefresh(root);
                        return memo.Key == DriveType.Network;
                    }
                }
                // First query of the session for this letter: no stale answer
                // exists, one blocking probe is unavoidable.
                DriveType type = new DriveInfo(root).DriveType;
                lock (DriveTypeGate) { DriveTypeMemo[root] = new KeyValuePair<DriveType, int>(type, now); }
                return type == DriveType.Network;
            }
            catch { }
            return false;
        }

        private static readonly HashSet<string> DriveTypeRefreshQueued =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static void QueueDriveTypeRefresh(string root)
        {
            lock (DriveTypeGate)
            {
                if (!DriveTypeRefreshQueued.Add(root)) return;
            }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    DriveType type = new DriveInfo(root).DriveType;
                    lock (DriveTypeGate)
                    {
                        DriveTypeMemo[root] = new KeyValuePair<DriveType, int>(type, Environment.TickCount);
                    }
                }
                catch { }
                finally
                {
                    lock (DriveTypeGate) { DriveTypeRefreshQueued.Remove(root); }
                }
            });
        }

        private static string BuildIconCacheDir()
        {
            try { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "iconcache"); }
            catch { return null; }
        }

        // Stable cache file name: MD5 of "L|<lower path>". No mtime component -
        // the icon is pulled from the shell exactly once per path and served
        // from this folder ever after (refresh only via the manual rebuild), so
        // a dead path or an absent drive keeps its last known icon without a
        // single probe of the target. Legacy names (older builds hashed the
        // mtime in) are resolved by DiskCacheGetMigrated on the first miss.
        private static string DiskCacheFile(string path, bool large)
        {
            if (IconCacheDir == null || string.IsNullOrEmpty(path)) return null;
            try
            {
                return CacheFileForKey((large ? "L" : "S") + "|" + path.ToLowerInvariant());
            }
            catch { return null; }
        }

        // The pre-stable-key name: local files hashed their mtime in; folders,
        // network and shell: paths already used the bare key (nothing to move).
        private static string LegacyDiskCacheFile(string path, bool large)
        {
            try
            {
                string src = path.ToLowerInvariant();
                if (IsNetworkPath(path) || src.StartsWith("shell:", StringComparison.Ordinal)) return null;
                bool isDir;
                try { isDir = Directory.Exists(path); } catch { isDir = false; }
                if (!isDir)
                    src += "|" + File.GetLastWriteTimeUtc(path).Ticks.ToString("x");
                return CacheFileForKey((large ? "L" : "S") + "|" + src);
            }
            catch { return null; }
        }

        // Reads the stable-key PNG; on a miss tries the legacy mtime-hashed name
        // and renames the file in place (same folder - no re-extraction, no
        // re-write). The stat this costs happens only here, on a miss, never on
        // regular hits.
        private static Image DiskCacheGetMigrated(string path, bool large, string file)
        {
            Image img = DiskCacheGet(file);
            if (img != null || file == null) return img;
            // Skip legacy mtime-hashed stat calls completely when the disk cache is empty.
            if (DiskIndexCount() == 0) return null;
            try
            {
                string legacy = LegacyDiskCacheFile(path, large);
                if (legacy == null || string.Equals(legacy, file, StringComparison.OrdinalIgnoreCase) || !DiskIndexContains(legacy)) return null;
                Image old = DiskCacheGet(legacy);
                if (old == null) return null;
                try { File.Move(legacy, file); DiskIndexRemove(legacy); DiskIndexAdd(file); } catch { }
                return old;
            }
            catch { return null; }
        }

        private static Image DiskCacheGet(string file)
        {
            try
            {
                if (file == null || !DiskIndexContains(file)) return null;
                // Decode from bytes and clone into a standalone Bitmap:
                // new Bitmap(file) locks the file, and new Bitmap(ms) requires ms to stay alive for Save().
                Bitmap bmp;
                using (var ms = new MemoryStream(File.ReadAllBytes(file)))
                using (var tmp = Image.FromStream(ms, true, true))
                    bmp = new Bitmap(tmp);
                if (!HasVisiblePixels(bmp))
                {
                    bmp.Dispose();
                    DiskIndexRemove(file);
                    try { File.Delete(file); } catch { }
                    return null;
                }
                return bmp;
            }
            catch (FileNotFoundException)
            {
                DiskIndexRemove(file);
                return null;
            }
            catch { return null; }
        }

        // Generic key/value access to the persistent cache folder (same cleanup
        // rules). Used by the media frame extractor: same folder, custom key that
        // already includes the source mtime.
        public static Image DiskCacheGetByKey(string key)
        {
            return DiskCacheGet(CacheFileForKey(key));
        }

        public static void DiskCachePutByKey(string key, Image img)
        {
            DiskCachePut(CacheFileForKey(key), img);
        }

        internal static void DiskCacheDeleteByKey(string key)
        {
            try
            {
                string file = CacheFileForKey(key);
                if (file != null)
                {
                    DiskIndexRemove(file);
                    if (File.Exists(file)) File.Delete(file);
                }
            }
            catch { }
        }

        private static readonly char[] HexDigits = "0123456789abcdef".ToCharArray();

        [ThreadStatic]
        private static System.Security.Cryptography.MD5 tlsMd5;
        [ThreadStatic]
        private static char[] tlsHexChars;

        internal static string CacheFileForKey(string key)
        {
            if (IconCacheDir == null || string.IsNullOrEmpty(key)) return null;
            try
            {
                var md5 = tlsMd5;
                if (md5 == null)
                {
                    md5 = System.Security.Cryptography.MD5.Create();
                    tlsMd5 = md5;
                }
                var bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                var chars = tlsHexChars;
                int hexLen = bytes.Length * 2;
                if (chars == null || chars.Length != hexLen + 4)
                {
                    chars = new char[hexLen + 4];
                    chars[hexLen] = '.';
                    chars[hexLen + 1] = 'p';
                    chars[hexLen + 2] = 'n';
                    chars[hexLen + 3] = 'g';
                    tlsHexChars = chars;
                }
                for (int i = 0; i < bytes.Length; i++)
                {
                    int b = bytes[i];
                    chars[i * 2] = HexDigits[b >> 4];
                    chars[i * 2 + 1] = HexDigits[b & 0x0F];
                }
                return Path.Combine(IconCacheDir, new string(chars));
            }
            catch { return null; }
        }

        private static void DiskCachePut(string file, Image img)
        {
            string tmp = null;
            try
            {
                if (file == null || img == null) return;
                if (System.Threading.Interlocked.Exchange(ref diskDirCreated, 1) == 0)
                    Directory.CreateDirectory(IconCacheDir);
                tmp = file + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
                try
                {
                    img.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
                }
                catch (DirectoryNotFoundException)
                {
                    Directory.CreateDirectory(IconCacheDir);
                    img.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
                }
                if (DiskIndexContains(file))
                {
                    try { File.Replace(tmp, file, null); tmp = null; }
                    catch
                    {
                        if (File.Exists(file)) File.Delete(file);
                        File.Move(tmp, file);
                        tmp = null;
                    }
                }
                else
                {
                    if (File.Exists(file)) File.Delete(file);
                    File.Move(tmp, file);
                    tmp = null;
                }
                DiskIndexAdd(file);
                if (System.Threading.Interlocked.Exchange(ref diskCleanupDone, 1) == 0)
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate { DiskCacheCleanup(); });
            }
            catch { }
            finally
            {
                if (tmp != null) { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
            }
        }

        // Keeps the cache folder bounded; past the caps the oldest half goes.
        private static void DiskCacheCleanup()
        {
            try
            {
                var dir = new DirectoryInfo(IconCacheDir);
                if (!dir.Exists) return;
                var files = dir.GetFiles("*.png");
                long total = 0;
                foreach (var f in files) total += f.Length;
                if (files.Length <= 3000 && total <= 64L * 1024 * 1024) return;
                Array.Sort(files, delegate(FileInfo a, FileInfo b) { return a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc); });
                int keep = files.Length / 2;
                for (int i = 0; i < files.Length - keep; i++)
                {
                    try { files[i].Delete(); DiskIndexRemove(files[i].FullName); } catch { }
                }
            }
            catch { }
        }

        // Icon for any item path: shell: namespace paths (UWP apps) go through the
        // IShellItemImageFactory, everything else through the regular extraction.
        // Cached twice: in memory per session, and as a PNG next to the exe so an
        // icon is pulled from the shell exactly once per tile lifetime (at add
        // time) and every restart just decodes the file. See the disk cache note.
        public static Image GetIconAuto(string path, bool large)
        {
            string key = (large ? "L|" : "S|") + path;
            Image hit = CacheGet(key);
            if (hit != null) return hit;
            string diskFile = DiskCacheFile(path, large);
            Image img = DiskCacheGetMigrated(path, large, diskFile);
            if (img == null)
            {
                img = ExtractIconAuto(path, large);
                if (img != null) DiskCachePut(diskFile, img);
            }
            return CachePutAndClone(key, img);
        }

        // Cached-only probe of GetIconAuto: returns the icon when it is already
        // in the session memory cache or the persistent disk cache and NEVER
        // extracts (no shell call, no network). Panel rebuilds use it to assign
        // known icons synchronously - the panel then appears complete instead of
        // refilling tile by tile from the extraction queue (the "flickering
        // icons" on every move / tab switch). Not cached → false, the caller
        // falls back to the async path.
        public static bool TryGetCachedAuto(string path, bool large, out Image img)
        {
            img = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string key = (large ? "L|" : "S|") + path;
                Image hit = CacheGet(key);
                if (hit != null) { img = hit; return true; }
                if (IsNetworkPath(path)) return false; // never stat a share on the UI thread
                string diskFile = DiskCacheFile(path, large);
                img = DiskCacheGetMigrated(path, large, diskFile);
                if (img == null) return false;
                img = CachePutAndClone(key, img);
                return img != null;
            }
            catch { img = null; return false; }
        }

        // Zero-clone UI-thread variant of TryGetCachedAuto. Callers MUST release
        // the returned Image with ReleaseImage (never raw Dispose).
        internal static bool TryAcquireCachedAuto(string path, bool large, out Image img)
        {
            img = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string key = (large ? "L|" : "S|") + path;
                Image hit = CacheAcquire(key);
                if (hit != null) { img = hit; return true; }
                if (IsNetworkPath(path)) return false;
                string diskFile = DiskCacheFile(path, large);
                Image loaded = DiskCacheGetMigrated(path, large, diskFile);
                if (loaded == null) return false;
                img = CachePut(key, loaded, true);
                return img != null;
            }
            catch { img = null; return false; }
        }

        // Cached-only probe of LoadAny: the session cache first, then the
        // iconcache\ copy LoadAny wrote for image files (custom tile icons are
        // served from our folder without re-reading the source file).
        public static bool TryGetCachedAny(string path, out Image img)
        {
            img = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                img = CacheGet("A|" + path);
                if (img != null) return true;
                img = DiskCacheGetByKey("A|" + path);
                if (img == null) return false;
                img = CachePutAndClone("A|" + path, img);
                return img != null;
            }
            catch { img = null; return false; }
        }

        // Zero-clone UI-thread variant of TryGetCachedAny. Callers MUST release
        // the returned Image with ReleaseImage (never raw Dispose).
        internal static bool TryAcquireCachedAny(string path, out Image img)
        {
            img = null;
            try
            {
                if (string.IsNullOrEmpty(path)) return false;
                string key = "A|" + path;
                Image hit = CacheAcquire(key);
                if (hit != null) { img = hit; return true; }
                Image loaded = DiskCacheGetByKey(key);
                if (loaded == null) return false;
                img = CachePut(key, loaded, true);
                return img != null;
            }
            catch { img = null; return false; }
        }

        // Drops the whole icon cache (session dictionary + iconcache\ PNG files).
        // Used by the settings "rebuild icons" button so every tile re-extracts
        // fresh icons from the shell on the next render. Returns the number of
        // deleted cache files.
        public static int ClearAllCaches()
        {
            int removed = 0;
            List<Image> toDispose = null;
            lock (CacheGate)
            {
                toDispose = new List<Image>(IconCache.Count);
                foreach (var e in IconCache.Values)
                {
                    if (e != null && e.Img != null) DecrementSharedLocked(e.Img, toDispose);
                }
                IconCache.Clear();
                IconCacheLru.Clear();
                iconCacheBytes = 0;
            }
            DisposeAll(toDispose);
            try
            {
                if (IconCacheDir != null)
                {
                    var dir = new DirectoryInfo(IconCacheDir);
                    if (dir.Exists)
                        foreach (var f in dir.GetFiles("*.png"))
                        {
                            try { f.Delete(); removed++; } catch { }
                        }
                }
            }
            catch { }
            DiskIndexClear();
            System.Threading.Interlocked.Exchange(ref diskCleanupDone, 1); // nothing left to clean up
            return removed;
        }

        private static Image ExtractIconAuto(string path, bool large)
        {
            try
            {
                string resolved = MainForm.ResolveLnkChain(path);
                if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
                    path = resolved;
            }
            catch { }
            try
            {
                if (ShellItemApi.IsShellPath(path))
                    return ShellItemApi.GetShellIcon(path, large ? 96 : 48);
            }
            catch { }
            return GetIcon(path, large);
        }

        private static int imlErrorLogged;

        public static Image GetIcon(string path, bool large)
        {
            // SHGFI_SYSICONINDEX alone returns iIcon = 0 on some systems, which makes
            // every item render the generic blank-page icon. Requesting SHGFI_ICON as well makes
            // the shell resolve the real system image list index into iIcon.
            // Use raw IntPtr + comctl32 ImageList_GetIcon instead of an IImageList RCW:
            // SHGetImageList returns a process-wide singleton pointer, so an RCW bound to
            // one STA apartment throws InvalidCastException (E_NOINTERFACE) when another
            // STA thread calls SHGetImageList concurrently.
            try
            {
                SHFILEINFO shinfo = new SHFILEINFO();
                uint flags = SHGFI_ICON | SHGFI_SYSICONINDEX | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON);
                IntPtr res = SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                if (res != IntPtr.Zero)
                {
                    if (shinfo.hIcon != IntPtr.Zero) DestroyIcon(shinfo.hIcon);
                    Guid iidImageList = IID_IImageList;
                    IntPtr himl = IntPtr.Zero;
                    bool gotHiml = false;
                    try
                    {
                        int hres = SHGetImageList(large ? SHIL_JUMBO : SHIL_EXTRALARGE, ref iidImageList, out himl);
                        gotHiml = hres == 0 && himl != IntPtr.Zero;
                        if (gotHiml)
                        {
                            IntPtr hIcon = ImageList_GetIcon(himl, shinfo.iIcon, (uint)ILD_TRANSPARENT);
                            if (hIcon != IntPtr.Zero)
                            {
                                Icon icon = (Icon)Icon.FromHandle(hIcon).Clone();
                                DestroyIcon(hIcon);
                                var bmp = icon.ToBitmap();
                                icon.Dispose();
                                bool allTrans;
                                var trimmed = TrimTransparent(bmp, out allTrans);
                                if (allTrans) { trimmed.Dispose(); }
                                else return trimmed;
                            }
                        }
                    }
                    finally
                    {
                        if (gotHiml) { try { Marshal.Release(himl); } catch { } }
                    }
                }
            }
            catch (InvalidCastException ex)
            {
                if (System.Threading.Interlocked.Exchange(ref imlErrorLogged, 1) == 0)
                    AppLog.Write("IconExtractor.GetIcon (iml, suppressed after first)", ex);
            }
            catch (Exception ex)
            {
                AppLog.Write("IconExtractor.GetIcon (iml)", ex);
            }

            // High-res shell fallback (STA preferred) before dropping down to 32x32 SHGetFileInfo.
            bool isSta = false;
            try { isSta = System.Threading.Thread.CurrentThread.GetApartmentState() == System.Threading.ApartmentState.STA; }
            catch { }
            if (isSta && large)
            {
                try
                {
                    Bitmap crisp = ShellItemApi.GetShellIcon(path, 256);
                    if (crisp != null) return crisp;
                }
                catch { }
            }

            // Fallback
            try
            {
                SHFILEINFO shinfo = new SHFILEINFO();
                uint flags = SHGFI_ICON | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON);
                IntPtr res = SHGetFileInfo(path, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), flags);
                if (res != IntPtr.Zero && shinfo.hIcon != IntPtr.Zero)
                {
                    Icon icon = (Icon)Icon.FromHandle(shinfo.hIcon).Clone();
                    DestroyIcon(shinfo.hIcon);
                    var bmp = icon.ToBitmap();
                    icon.Dispose();
                    bool allTrans;
                    var trimmed = TrimTransparent(bmp, out allTrans);
                    if (allTrans) { trimmed.Dispose(); return null; }
                    return trimmed;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("IconExtractor.GetIcon (fallback)", ex);
            }
            return null;
        }

        // Loads an icon (.ico/.exe) or an image file (.png/.jpg/.bmp) as an Image.
        // Cached like GetIconAuto: custom tile icons would otherwise re-read and
        // re-decode the file on every panel rebuild. Image files also land in
        // iconcache\ (stable "A|" key), so after the first pull the source file
        // is never touched again - a manual rebuild refreshes it.
        private const int MaxCustomImageDim = 512;

        internal static Bitmap DownscaleIfHuge(Bitmap src, int maxDim)
        {
            if (src == null || maxDim <= 0 || (src.Width <= maxDim && src.Height <= maxDim)) return src;
            double scale = Math.Min(maxDim / (double)src.Width, maxDim / (double)src.Height);
            int nw = Math.Max(1, (int)Math.Round(src.Width * scale));
            int nh = Math.Max(1, (int)Math.Round(src.Height * scale));
            Bitmap scaled = null;
            try
            {
                scaled = new Bitmap(nw, nh, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(scaled))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(src, 0, 0, nw, nh);
                }
                src.Dispose();
                return scaled;
            }
            catch
            {
                if (scaled != null) { try { scaled.Dispose(); } catch { } }
                return src;
            }
        }

        public static Image LoadAny(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                string key = "A|" + path;
                Image hit = CacheGet(key);
                if (hit != null) return hit;
                Image img = null;
                string lower = path.ToLowerInvariant();
                if (lower.EndsWith(".exe") || lower.EndsWith(".ico"))
                    img = GetIconAuto(path, true);
                else
                {
                    img = DiskCacheGetByKey(key);
                    if (img == null)
                    {
                        Bitmap raw;
                        using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                        using (var tmp = Image.FromStream(ms, true, true))
                            raw = new Bitmap(tmp);
                        // Keep crisp up to 512 px for 4x4/6x6 & HiDPI; cap multi-megapixel photos.
                        img = DownscaleIfHuge(raw, MaxCustomImageDim);
                        if (img != null) DiskCachePutByKey(key, img);
                    }
                }
                return CachePutAndClone(key, img);
            }
            catch (Exception ex)
            {
                AppLog.Write("IconExtractor.LoadAny", ex);
                return null;
            }
        }

        // Shell icons often carry large fully transparent margins (some apps have no 256px
        // frame, leaving a tiny glyph in the corner of the jumbo canvas). Crop to the visible
        // glyph so tiles can scale it up instead of showing a small icon with dead space.
        [ThreadStatic]
        private static byte[] tlsRowBuf;
        [ThreadStatic]
        private static byte[] tlsPixelBuf;

        internal static bool HasVisiblePixels(Bitmap src)
        {
            if (src == null || src.Width <= 0 || src.Height <= 0) return false;
            int w = src.Width, h = src.Height;
            var bd = src.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride;
                int absStride = Math.Abs(stride);
                var row = tlsRowBuf;
                if (row == null || row.Length < absStride)
                {
                    row = new byte[absStride];
                    tlsRowBuf = row;
                }
                long baseAddr = bd.Scan0.ToInt64();
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(baseAddr + (long)y * stride), row, 0, absStride);
                    for (int x = 0; x < w; x++)
                    {
                        if (row[x * 4 + 3] > 0) return true;
                    }
                }
                return false;
            }
            catch { return true; }
            finally { src.UnlockBits(bd); }
        }

        // Detects blank, faint-shadow, speck-only, or flat white/black folder
        // previews/icons (e.g. corrupt white/transparent HBITMAPs from shell).
        // Flat colored icons (e.g. monochrome gold/blue glyphs) are preserved.
        // Zero-allocation: reuses tlsPixelBuf/tlsRowBuf.
        internal static bool IsBlankOrGhostFolderImage(Bitmap src)
        {
            if (src == null || src.Width < 8 || src.Height < 8) return true;
            int w = src.Width, h = src.Height;
            int minStrong = Math.Max(24, (int)((long)w * h / 20)); // >= 5% of trimmed area
            int strong = 0;
            bool hasFirst = false;
            byte fB = 0, fG = 0, fR = 0;
            bool hasVariance = false;
            var bd = src.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride;
                int absStride = Math.Abs(stride);
                int total = absStride * h;
                byte[] bytes = total <= 1024 * 1024 ? tlsPixelBuf : null;
                if (total <= 1024 * 1024 && (bytes == null || bytes.Length < total))
                {
                    bytes = new byte[total];
                    tlsPixelBuf = bytes;
                }
                if (bytes != null && stride > 0)
                {
                    Marshal.Copy(bd.Scan0, bytes, 0, total);
                    for (int y = 0; y < h; y++)
                    {
                        int rowStart = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            int idx = rowStart + x * 4;
                            if (bytes[idx + 3] >= 64)
                            {
                                strong++;
                                byte b = bytes[idx], g = bytes[idx + 1], r = bytes[idx + 2];
                                if (!hasFirst) { fB = b; fG = g; fR = r; hasFirst = true; }
                                else if (!hasVariance && (Math.Abs(b - fB) > 2 || Math.Abs(g - fG) > 2 || Math.Abs(r - fR) > 2))
                                    hasVariance = true;
                                if (strong >= minStrong && hasVariance) return false;
                            }
                        }
                    }
                }
                else
                {
                    var row = tlsRowBuf;
                    if (row == null || row.Length < absStride)
                    {
                        row = new byte[absStride];
                        tlsRowBuf = row;
                    }
                    long baseAddr = bd.Scan0.ToInt64();
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(new IntPtr(baseAddr + (long)y * stride), row, 0, absStride);
                        for (int x = 0; x < w; x++)
                        {
                            int idx = x * 4;
                            if (row[idx + 3] >= 64)
                            {
                                strong++;
                                byte b = row[idx], g = row[idx + 1], r = row[idx + 2];
                                if (!hasFirst) { fB = b; fG = g; fR = r; hasFirst = true; }
                                else if (!hasVariance && (Math.Abs(b - fB) > 2 || Math.Abs(g - fG) > 2 || Math.Abs(r - fR) > 2))
                                    hasVariance = true;
                                if (strong >= minStrong && hasVariance) return false;
                            }
                        }
                    }
                }
                if (strong < minStrong) return true;
                if (!hasVariance)
                {
                    bool flatWhite = fR >= 245 && fG >= 245 && fB >= 245;
                    bool flatBlack = fR <= 10 && fG <= 10 && fB <= 10;
                    if (flatWhite || flatBlack) return true;
                }
                return false;
            }
            catch { return false; }
            finally { src.UnlockBits(bd); }
        }

        internal static Bitmap TrimTransparent(Bitmap src, out bool allTransparent)
        {
            int solidPixels;
            return TrimTransparent(src, out allTransparent, out solidPixels, 1);
        }

        internal static Bitmap TrimTransparent(Bitmap src, out bool allTransparent, out int solidPixels, int minSolidPixels)
        {
            allTransparent = false;
            solidPixels = 0;
            int w = src.Width, h = src.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1;
            var bd = src.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = bd.Stride;
                int absStride = Math.Abs(stride);
                int total = absStride * h;
                byte[] bytes = total <= 1024 * 1024 ? tlsPixelBuf : null;
                if (total <= 1024 * 1024 && (bytes == null || bytes.Length < total))
                {
                    bytes = new byte[total];
                    tlsPixelBuf = bytes;
                }
                if (bytes != null && stride > 0)
                {
                    System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, bytes, 0, total);
                    for (int y = 0; y < h; y++)
                    {
                        int rowStart = y * stride;
                        for (int x = 0; x < w; x++)
                        {
                            if (bytes[rowStart + x * 4 + 3] > 16)
                            {
                                solidPixels++;
                                if (x < minX) minX = x;
                                if (y < minY) minY = y;
                                if (x > maxX) maxX = x;
                                if (y > maxY) maxY = y;
                            }
                        }
                    }
                }
                else
                {
                    var row = tlsRowBuf;
                    if (row == null || row.Length < absStride)
                    {
                        row = new byte[absStride];
                        tlsRowBuf = row;
                    }
                    long baseAddr = bd.Scan0.ToInt64();
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(new IntPtr(baseAddr + (long)y * stride), row, 0, absStride);
                        for (int x = 0; x < w; x++)
                        {
                            if (row[x * 4 + 3] > 16)
                            {
                                solidPixels++;
                                if (x < minX) minX = x;
                                if (y < minY) minY = y;
                                if (x > maxX) maxX = x;
                                if (y > maxY) maxY = y;
                            }
                        }
                    }
                }
            }
            finally
            {
                src.UnlockBits(bd);
            }

            if (maxX < 0 || solidPixels < minSolidPixels)
            {
                allTransparent = maxX < 0;
                return src; // caller disposes when allTransparent or solidPixels < minSolidPixels
            }
            var outBmp = src.Clone(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1), src.PixelFormat);
            src.Dispose();
            return outBmp;
        }

        // Draws the image centered inside dest, scaled to fit while preserving aspect ratio.
        public static void DrawFit(Graphics g, Image img, Rectangle dest)
        {
            DrawFit(g, img, dest, false);
        }

        public static void DrawFit(Graphics g, Image img, Rectangle dest, bool fastScale)
        {
            if (img.Width <= 0 || img.Height <= 0)
            {
                g.DrawImage(img, dest);
                return;
            }
            double scale = Math.Min(dest.Width / (double)img.Width, dest.Height / (double)img.Height);
            int dw = Math.Max(1, (int)Math.Round(img.Width * scale));
            int dh = Math.Max(1, (int)Math.Round(img.Height * scale));
            int x = dest.X + (dest.Width - dw) / 2;
            int y = dest.Y + (dest.Height - dh) / 2;
            if (fastScale)
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            }
            else
            {
                // The icons arrive at 96-256px and land on a ~50-70px tile (or
                // mini-grid cells inside folders): GDI+'s bilinear sampling drops
                // source rows on downscale and leaves glyph edges smudged. Always
                // use HighQualityBicubic at rest so every tile and folder icon stays crisp.
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            }
            g.DrawImage(img, new Rectangle(x, y, dw, dh));
        }
    }
}
