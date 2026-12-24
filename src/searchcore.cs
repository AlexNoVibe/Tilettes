using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WinPanel
{
    public class SearchItem
    {
        public string Name;
        public string Dir;
        public string FullPath;
        public bool IsDir;
        public long Size;
        // Precomputed for fast search: lowercase name and character bitmasks
        public string NameLower;
        public ulong MaskA; // a-z + 0-9
        public ulong MaskB; // cyrillic а-я + ё
    }

    // Background file index and fuzzy search that also understands the wrong
    // keyboard layout (typing "руддщц" finds "hellow" and vice versa).
    public static class SearchCore
    {
        public const string AllKey = "*:all";

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, List<SearchItem>> Indexes = new Dictionary<string, List<SearchItem>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, bool> Running = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, int> Scanned = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private const int CapPerRoot = 200000;

        private static string Normalize(string root)
        {
            if (string.IsNullOrEmpty(root)) return "";
            root = root.TrimEnd('\\');
            if (root.Length == 2 && root[1] == ':') root += "\\";
            return root.ToLowerInvariant();
        }

        // Returns the (possibly partially built) index for a root and starts the
        // background builder on first use. The returned list may grow over time.
        public static List<SearchItem> GetIndex(string root, out bool running, out int scanned)
        {
            string key = Normalize(root);
            lock (Gate)
            {
                List<SearchItem> list;
                if (!Indexes.TryGetValue(key, out list))
                {
                    list = new List<SearchItem>();
                    Indexes[key] = list;
                    Running[key] = true;
                    Scanned[key] = 0;
                    string[] roots = (key == Normalize(AllKey)) ? FixedRoots() : new string[] { root };
                    var t = new Thread(delegate() { Build(key, roots); });
                    t.IsBackground = true;
                    t.Priority = ThreadPriority.BelowNormal;
                    t.Start();
                }
                running = Running.ContainsKey(key) && Running[key];
                scanned = Scanned.ContainsKey(key) ? Scanned[key] : 0;
                return list;
            }
        }

        public static string[] FixedRoots()
        {
            var res = new List<string>();
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType == DriveType.Fixed && d.IsReady) res.Add(d.RootDirectory.FullName);
                    }
                    catch { }
                }
            }
            catch { }
            if (res.Count == 0) res.Add("C:\\");
            return res.ToArray();
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private struct WIN32_FIND_DATA
        {
            public FileAttributes dwFileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
            public uint nFileSizeHigh;
            public uint nFileSizeLow;
            public uint dwReserved0;
            public uint dwReserved1;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)]
            public string cFileName;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 14)]
            public string cAlternateFileName;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFileW(string lpFileName, out WIN32_FIND_DATA lpFindFileData);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern bool FindNextFileW(IntPtr hFindFile, out WIN32_FIND_DATA lpFindFileData);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FindClose(IntPtr hFindFile);

        private static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

        private static void Build(string key, string[] roots)
        {
            int count = 0;
            bool done = false;
            try
            {
                var queue = new Queue<string>();
                foreach (var r in roots) queue.Enqueue(r);
                var buf = new List<SearchItem>(400);
                var badNames = new string[] { "$recycle.bin", "system volume information" };

                while (queue.Count > 0 && !done)
                {
                    string dir = queue.Dequeue();
                    string pattern = dir.EndsWith("\\", StringComparison.Ordinal) ? dir + "*" : dir + "\\*";
                    WIN32_FIND_DATA fd;
                    IntPtr h = FindFirstFileW(pattern, out fd);
                    if (h == InvalidHandleValue) continue;
                    try
                    {
                        do
                        {
                            string name = fd.cFileName;
                            if (name == "." || name == "..") continue;
                            bool isDir = (fd.dwFileAttributes & FileAttributes.Directory) != 0;
                            string fullPath = dir.EndsWith("\\", StringComparison.Ordinal) ? dir + name : dir + "\\" + name;
                            if (isDir)
                            {
                                string nm = name.ToLowerInvariant();
                                bool skip = false;
                                foreach (var b in badNames) if (nm == b) { skip = true; break; }
                                if (!skip)
                                {
                                    var si = new SearchItem { Name = name, Dir = dir, FullPath = fullPath, IsDir = true };
                                    Prepare(si);
                                    buf.Add(si);
                                    if ((fd.dwFileAttributes & FileAttributes.ReparsePoint) == 0) queue.Enqueue(fullPath);
                                }
                            }
                            else
                            {
                                long size = ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                                var si = new SearchItem { Name = name, Dir = dir, FullPath = fullPath, IsDir = false, Size = size };
                                Prepare(si);
                                buf.Add(si);
                            }
                            count++;
                            if (count % 400 == 0) Flush(key, buf, count);
                            if (count >= CapPerRoot) { done = true; break; }
                        } while (FindNextFileW(h, out fd));
                    }
                    finally { FindClose(h); }
                }
                Flush(key, buf, count);
            }
            catch { }
            lock (Gate)
            {
                Running[key] = false;
                Scanned[key] = count;
            }
        }

        private static void Flush(string key, List<SearchItem> buf, int count)
        {
            if (buf.Count == 0) return;
            lock (Gate)
            {
                List<SearchItem> l;
                if (Indexes.TryGetValue(key, out l))
                {
                    if (l.Count < CapPerRoot) l.AddRange(buf);
                }
                Scanned[key] = count;
            }
            buf.Clear();
        }

        // ---------- fast prefilter: character bitmasks ----------

        public static void MakeMask(string s, out ulong maskA, out ulong maskB)
        {
            maskA = 0; maskB = 0;
            if (string.IsNullOrEmpty(s)) return;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 'a' && c <= 'z') maskA |= 1UL << (c - 'a');
                else if (c >= '0' && c <= '9') maskA |= 1UL << (26 + (c - '0'));
                else if (c >= 'а' && c <= 'я') maskB |= 1UL << (c - 'а');
                else if (c == 'ё') maskB |= 1UL << 32;
                else if (c > 127 && char.IsLetter(c)) maskB |= 1UL << (33 + ((int)c % 31));
            }
        }

        // Characters of `need` missing in `have` (population count of the difference).
        public static int MissingBits(ulong needA, ulong haveA, ulong needB, ulong haveB)
        {
            ulong missA = needA & ~haveA;
            ulong missB = needB & ~haveB;
            int n = 0;
            while (missA != 0) { missA &= missA - 1; n++; }
            while (missB != 0) { missB &= missB - 1; n++; }
            return n;
        }

        private static void Prepare(SearchItem it)
        {
            it.NameLower = (it.Name ?? "").ToLowerInvariant();
            MakeMask(it.NameLower, out it.MaskA, out it.MaskB);
        }

        // ---------- fuzzy + keyboard layout matching ----------

        // Active bilingual search pair code (e.g. "ru", "de", "fr", "en").
        // Every non-English code pairs that language with English (<CODE>-EN).
        public static string SearchPair = "ru";

        public static string PairLabel(string code)
        {
            string c = string.IsNullOrEmpty(code) ? "en" : code.Trim().ToLowerInvariant();
            if (c == "en") return "EN";
            return c.ToUpperInvariant() + "-EN";
        }

        private static readonly string EnKeys = "qwertyuiop[]asdfghjkl;'zxcvbnm,./`";
        private static readonly string RuKeys = "йцукенгшщзхъфывапролджэячсмитьбю.ё";

        // Layout pairs (src -> dst). Every pair is bidirectional with US QWERTY.
        private static readonly Dictionary<string, string[]> PairMaps = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "ru", new string[] { EnKeys, RuKeys, RuKeys, EnKeys } },
            { "de", new string[] {
                "yz[]';-/\\`", "zyü+öä-ß#^",
                "zyü+öä-ß#^", "yz[]';-/\\`"
            } },
            { "fr", new string[] {
                "qawz;m,./'[ ]2790".Replace(" ", ""), "aqzwm,;:!ù^$éèçà",
                "aqzwm,;:!ù^$éèçà", "qawz;m,./'[]2790"
            } },
            { "es", new string[] {
                ";/['", "ñ-`´",
                "ñ-`´", ";/['"
            } },
            { "pt", new string[] {
                ";/", "ç;",
                "ç", ";"
            } },
            { "it", new string[] {
                ";'[\\]/", "òàèù+-",
                "òàèéù+-", ";'[[\\]/"
            } },
            { "pl", new string[] {
                "yz[];'\\", "zyżśłąó",
                "zyżśłąó", "yz[];'\\"
            } },
            { "ja", new string[] {
                "1234567890-qwertyuiopasdfghjkl;'zxcvbnm,./",
                "ぬふあうえおやゆよわほたていすかんなにらせちとしはきくまのりれけつさそひこみもねるめ",
                "ぬふあうえおやゆよわほたていすかんなにらせちとしはきくまのりれけつさそひこみもねるめ",
                "1234567890-qwertyuiopasdfghjkl;'zxcvbnm,./"
            } }
        };

        private static string MapChars(string s, string src, string dst)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
            {
                char lo = char.ToLowerInvariant(c);
                int idx = src.IndexOf(lo);
                if (idx < 0 || idx >= dst.Length)
                {
                    sb.Append(c);
                    continue;
                }
                char mapped = dst[idx];
                sb.Append(char.IsUpper(c) ? char.ToUpperInvariant(mapped) : mapped);
            }
            return sb.ToString();
        }

        private static string FoldDiacritics(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case 'ä': case 'á': case 'à': case 'â': case 'ã': case 'ą': sb.Append('a'); break;
                    case 'ö': case 'ó': case 'ò': case 'ô': case 'õ': sb.Append('o'); break;
                    case 'ü': case 'ú': case 'ù': case 'û': sb.Append('u'); break;
                    case 'é': case 'è': case 'ê': case 'ë': case 'ę': sb.Append('e'); break;
                    case 'í': case 'ì': case 'î': case 'ï': sb.Append('i'); break;
                    case 'ç': case 'ć': sb.Append('c'); break;
                    case 'ñ': case 'ń': sb.Append('n'); break;
                    case 'ł': sb.Append('l'); break;
                    case 'ś': sb.Append('s'); break;
                    case 'ź': case 'ż': sb.Append('z'); break;
                    case 'ß': sb.Append("ss"); break;
                    case 'œ': sb.Append("oe"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        private static string SwapKana(string s, bool toKatakana)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (toKatakana && c >= '\u3041' && c <= '\u3096') sb.Append((char)(c + 0x60));
                else if (!toKatakana && c >= '\u30A1' && c <= '\u30F6') sb.Append((char)(c - 0x60));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static void AddVariant(List<string> list, string v)
        {
            if (!string.IsNullOrEmpty(v) && !list.Contains(v)) list.Add(v);
        }

        public static string Translate(string s, bool toRu)
        {
            return toRu ? MapChars(s, EnKeys, RuKeys) : MapChars(s, RuKeys, EnKeys);
        }

        public static List<string> Variants(string query)
        {
            return VariantsForPair(query, SearchPair);
        }

        public static List<string> Variants(string query, int allowLevel)
        {
            return VariantsForPair(query, SearchPair);
        }

        public static List<string> VariantsForPair(string query, string pair)
        {
            var variants = new List<string>();
            string q = (query ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0) return variants;
            variants.Add(q);

            string p = string.IsNullOrEmpty(pair) ? "ru" : pair.Trim().ToLowerInvariant();
            if (p == "ja")
            {
                string hira = SwapKana(q, false);
                string kata = SwapKana(q, true);
                AddVariant(variants, hira);
                AddVariant(variants, kata);
                string[] jaMaps;
                if (PairMaps.TryGetValue("ja", out jaMaps))
                {
                    AddVariant(variants, MapChars(hira, jaMaps[0], jaMaps[1]));
                    AddVariant(variants, SwapKana(MapChars(hira, jaMaps[0], jaMaps[1]), true));
                    AddVariant(variants, MapChars(hira, jaMaps[2], jaMaps[3]));
                }
                return variants;
            }

            string[] maps;
            if (PairMaps.TryGetValue(p, out maps))
            {
                AddVariant(variants, MapChars(q, maps[0], maps[1]));
                AddVariant(variants, MapChars(q, maps[2], maps[3]));
            }

            string folded = FoldDiacritics(q);
            AddVariant(variants, folded);
            if (maps != null && folded != q)
            {
                AddVariant(variants, MapChars(folded, maps[0], maps[1]));
                AddVariant(variants, MapChars(folded, maps[2], maps[3]));
            }
            return variants;
        }

        public static int Score(string textLower, List<string> variants)
        {
            return Score(textLower, variants, 4);
        }

        public static int Score(string textLower, List<string> variants, int allowLevel)
        {
            if (string.IsNullOrEmpty(textLower) || variants == null) return -1;
            int best = -1;
            for (int i = 0; i < variants.Count; i++)
            {
                int s = ScoreOne(textLower, variants[i], allowLevel);
                if (s > best) best = s;
            }
            return best;
        }

        public static int ScoreMeta(List<string> metas, List<string> variants, bool inMeta, bool inPaths, bool inDesc, int allowLevel)
        {
            if (metas == null || variants == null || variants.Count == 0) return -1;
            int best = -1;
            // Metas layout: [0]=name, [1]=fileName, [2]=parent folder, [3]=grandparent,
            // [4]=full path, [5]=extension, then shortcut target/version info entries.
            for (int k = 0; k < variants.Count; k++)
            {
                for (int i = 0; i < metas.Count; i++)
                {
                    if (i == 4 && !inPaths) continue;
                    if (i >= 6 && !inMeta) continue;
                    if (i == 1 && !inMeta) continue;
                    int s = ScoreOne(metas[i], variants[k], allowLevel);
                    if (s > best) best = s;
                }
            }
            return best;
        }

        private static int ScoreOne(string name, string v, int allowLevel)
        {
            if (v.Length == 0) return -1;
            if (name.StartsWith(v, StringComparison.Ordinal)) return 1000 - name.Length;
            int idx = name.IndexOf(v, StringComparison.Ordinal);
            if (idx >= 0)
            {
                // A hit right after a separator (space, slash, dash, dot...) is a
                // "word start" match and ranks clearly above a mid-word hit.
                char p = name[idx - 1];
                bool boundary = p == ' ' || p == '\\' || p == '/' || p == '_' || p == '-' ||
                                p == '.' || p == '[' || p == '(';
                return 700 + (boundary ? 60 : 0) - idx * 2 - name.Length;
            }

            // Relaxed fuzzy pass. allowLevel lowers sensitivity: it widens the
            // typo tolerance and the acceptable target length.
            int lenDiff = name.Length - v.Length;
            int maxLenDiff = 16 + allowLevel * 8;
            if (lenDiff < 0 || lenDiff > maxLenDiff) return -1;
            int allow = allowLevel <= 0 ? 0 : Math.Max(1, (int)Math.Round(v.Length / (6.0 - allowLevel)));
            if (allowLevel >= 3) allow = Math.Max(allow, 3);
            int cost = ApproxSubsequence(name, v, allow);
            if (cost < 0) return -1;
            return 300 - cost * 40 - lenDiff * 3;
        }

        public static int ScoreVariant(string textLower, string variant)
        {
            return ScoreOne(textLower, variant, fuzzyLevelStatic);
        }

        // Snapshot of the panel search settings for background threads.
        public static int fuzzyLevelStatic = 2;

        private static int ScoreOne(string name, string v)
        {
            if (v.Length == 0) return -1;
            if (name.StartsWith(v, StringComparison.Ordinal)) return 1000 - name.Length;
            int idx = name.IndexOf(v, StringComparison.Ordinal);
            if (idx >= 0) return 700 - idx * 2 - name.Length;

            // Relaxed fuzzy pass: typos (substitutions) and wide gaps are welcome;
            // only targets not much longer than the query participate (keeps paths out).
            int lenDiff = name.Length - v.Length;
            if (lenDiff < 0 || lenDiff > 16) return -1;
            int allow = Math.Max(1, v.Length / 4);
            int cost = ApproxSubsequence(name, v, allow);
            if (cost < 0) return -1;
            return 400 - cost * 40 - lenDiff * 3;
        }

        [ThreadStatic]
        private static int[] tlsPrev;
        [ThreadStatic]
        private static int[] tlsCur;

        // Minimal substitutions needed to match v as a subsequence of name,
        // bounded by the allowance (-1 when it cannot fit).
        private static int ApproxSubsequence(string name, string v, int allow)
        {
            int m = v.Length;
            if (m == 0) return 0;
            const int INF = 1000;
            int need = m + 1;
            var prev = tlsPrev;
            var cur = tlsCur;
            if (prev == null || prev.Length < need)
            {
                prev = new int[Math.Max(need, 64)];
                cur = new int[prev.Length];
                tlsPrev = prev;
                tlsCur = cur;
            }
            for (int j = 1; j <= m; j++) prev[j] = INF;
            prev[0] = 0;
            int best = INF;
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                for (int j = 0; j <= m; j++) cur[j] = prev[j];
                int jmax = Math.Min(m, i + 1);
                for (int j = 1; j <= jmax; j++)
                {
                    int p = prev[j - 1];
                    if (p < INF)
                    {
                        int missCost = 0;
                        if (c != v[j - 1])
                        {
                            // Digits count double: codes like perf0250 vs perf0261 are
                            // different names, while letter typos stay cheap.
                            bool digit = (c >= '0' && c <= '9') || (v[j - 1] >= '0' && v[j - 1] <= '9');
                            missCost = digit ? 2 : 1;
                        }
                        int cand = p + missCost;
                        if (cand < cur[j]) cur[j] = cand;
                    }
                }
                var tmp = prev; prev = cur; cur = tmp;
                if (prev[m] < best) best = prev[m];
                if (best == 0) break;
            }
            return best <= allow ? best : -1;
        }

        // Searches a snapshot of the given index list. Safe to call while the
        // background builder is still appending (the list is locked while read).
        // A cheap character-mask prefilter skips most of the candidates first.
        public static List<SearchItem> Run(string query, List<SearchItem> source, int limit)
        {
            var res = new List<SearchItem>();
            if (source == null) return res;
            var variants = Variants(query);
            int vn = variants.Count;
            if (vn == 0) return res;
            var vA = new ulong[vn];
            var vB = new ulong[vn];
            var vAllow = new int[vn];
            for (int k = 0; k < vn; k++)
            {
                MakeMask(variants[k], out vA[k], out vB[k]);
                vAllow[k] = Math.Max(1, variants[k].Length / 4);
            }

            SearchItem[] snapshot;
            lock (Gate)
            {
                snapshot = source.ToArray();
            }
            var scored = new List<KeyValuePair<int, SearchItem>>();
            for (int i = 0; i < snapshot.Length; i++)
            {
                var it = snapshot[i];
                string nm = it.NameLower;
                if (nm == null) nm = (it.Name ?? "").ToLowerInvariant();
                ulong iA = it.MaskA, iB = it.MaskB;
                if (iA == 0 && iB == 0 && nm.Length > 0) MakeMask(nm, out iA, out iB);
                int best = -1;
                for (int k = 0; k < vn; k++)
                {
                    if (MissingBits(vA[k], iA, vB[k], iB) > vAllow[k]) continue;
                    int s = ScoreOne(nm, variants[k], 4);
                    if (s > best) best = s;
                }
                if (best >= 0) scored.Add(new KeyValuePair<int, SearchItem>(best, it));
            }
            scored.Sort(delegate(KeyValuePair<int, SearchItem> a, KeyValuePair<int, SearchItem> b)
            {
                if (b.Key != a.Key) return b.Key - a.Key;
                return string.Compare(a.Value.Name, b.Value.Name, StringComparison.OrdinalIgnoreCase);
            });
            int n = Math.Min(limit, scored.Count);
            for (int i = 0; i < n; i++) res.Add(scored[i].Value);
            return res;
        }
    }
}

namespace WinPanel
{
    public static class SearchCoreMini
    {
        // Removes results that matched only in fields the user turned off.
        // The file index matches names and paths; a hit is "path-only" when
        // the query is NOT contained in the item's own name (it matched via
        // parent folders). Files have no descriptions here, so inDesc is unused.
        public static void ApplyMiniSearchToggles(List<SearchItem> res, bool inMeta, bool inPaths, bool inDesc)
        {
            if (res == null || res.Count == 0) return;
            if (inMeta && inPaths) return;
            string q = LastQueryLower;
            var kept = new List<SearchItem>();
            foreach (var it in res)
            {
                string nm = it.NameLower;
                if (string.IsNullOrEmpty(nm)) nm = (it.Name ?? "").ToLowerInvariant();
                bool nameHit = q.Length > 0 && nm.Contains(q);
                bool pathHit = false;
                if (!nameHit) pathHit = IsPathHit(it, q);
                if (!nameHit && !pathHit) continue; // should not happen
                if (!nameHit && pathHit && !inPaths) continue;
                if (nameHit && !inMeta) continue;
                kept.Add(it);
            }
            res.Clear();
            res.AddRange(kept);
        }

        // Path hit: the query occurs in some ancestor folder of the item.
        private static bool IsPathHit(SearchItem it, string q)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(it.FullPath ?? "") ?? "";
                while (dir.Length > 0)
                {
                    if (dir.ToLowerInvariant().Contains(q)) return true;
                    dir = System.IO.Path.GetDirectoryName(dir) ?? "";
                }
            }
            catch { }
            return false;
        }

        // Set by MiniExplorerForm right before toggles are applied.
        public static string LastQueryLower = "";
    }
}
