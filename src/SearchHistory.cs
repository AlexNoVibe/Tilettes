using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace WinPanel
{
    // One remembered search: what the user typed and what they actually opened.
    // "Постоянно пишу games и жму games папку" - this pair gets remembered and
    // later ranks above everything else for that query.
    public class SearchHistoryEntry
    {
        public string Query { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public bool IsFolder { get; set; }
        public int Count { get; set; }
        public string LastUsed { get; set; }
    }

    // Load/save and ranking of the search history (searchHistory.xml next to the
    // exe). Recording can be disabled in the settings; the file is capped.
    public static class SearchHistoryStore
    {
        private static readonly object Gate = new object();
        private static List<SearchHistoryEntry> entries;
        private const int MaxEntries = 300;

        private static string FilePath()
        {
            try { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "searchHistory.xml"); }
            catch { return "searchHistory.xml"; }
        }

        public static void Load()
        {
            lock (Gate)
            {
                entries = new List<SearchHistoryEntry>();
                string p = FilePath();
                try
                {
                    if (File.Exists(p))
                    {
                        var rs = new XmlReaderSettings
                        {
                            DtdProcessing = DtdProcessing.Prohibit,
                            XmlResolver = null,
                            IgnoreComments = true,
                            IgnoreWhitespace = true
                        };
                        using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
                        using (var xr = XmlReader.Create(fs, rs))
                        {
                            if (xr.MoveToContent() != XmlNodeType.Element || xr.Name != "ArrayOfSearchHistoryEntry")
                                throw new XmlException("Invalid SearchHistory root element");
                            if (xr.IsEmptyElement) { xr.Read(); return; }
                            xr.ReadStartElement();
                            while (xr.NodeType == XmlNodeType.Element)
                            {
                                if (xr.Name == "SearchHistoryEntry")
                                {
                                    var e = new SearchHistoryEntry();
                                    if (xr.IsEmptyElement) { xr.Read(); }
                                    else
                                    {
                                        xr.ReadStartElement();
                                        while (xr.NodeType == XmlNodeType.Element)
                                        {
                                            switch (xr.Name)
                                            {
                                                case "Query": e.Query = xr.ReadElementContentAsString(); break;
                                                case "Name": e.Name = xr.ReadElementContentAsString(); break;
                                                case "Path": e.Path = xr.ReadElementContentAsString(); break;
                                                case "IsFolder": e.IsFolder = XmlConvert.ToBoolean(xr.ReadElementContentAsString()); break;
                                                case "Count": e.Count = XmlConvert.ToInt32(xr.ReadElementContentAsString()); break;
                                                case "LastUsed": e.LastUsed = xr.ReadElementContentAsString(); break;
                                                default: xr.Skip(); break;
                                            }
                                        }
                                        xr.ReadEndElement();
                                    }
                                    entries.Add(e);
                                }
                                else xr.Skip();
                            }
                            xr.ReadEndElement();
                        }
                    }
                }
                catch (Exception ex) { DataGuard.OnReadFailure(p, "SearchHistory.Load", ex); }
            }
        }

        public static void Save()
        {
            try
            {
                lock (Gate)
                {
                    var ws = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                    using (var fs = new FileStream(FilePath(), FileMode.Create, FileAccess.Write, FileShare.None))
                    using (var w = XmlWriter.Create(fs, ws))
                    {
                        w.WriteStartDocument();
                        w.WriteStartElement("ArrayOfSearchHistoryEntry");
                        if (entries != null)
                        {
                            foreach (var e in entries)
                            {
                                if (e == null) continue;
                                w.WriteStartElement("SearchHistoryEntry");
                                if (e.Query != null) w.WriteElementString("Query", e.Query);
                                if (e.Name != null) w.WriteElementString("Name", e.Name);
                                if (e.Path != null) w.WriteElementString("Path", e.Path);
                                w.WriteElementString("IsFolder", e.IsFolder ? "true" : "false");
                                w.WriteElementString("Count", e.Count.ToString(CultureInfo.InvariantCulture));
                                if (e.LastUsed != null) w.WriteElementString("LastUsed", e.LastUsed);
                                w.WriteEndElement();
                            }
                        }
                        w.WriteEndElement();
                        w.WriteEndDocument();
                    }
                }
            }
            catch (Exception ex) { AppLog.Write("SearchHistory.Save", ex); }
        }

        // Records a "query -> opened item" pair (UI thread only).
        public static void Record(string query, string name, string path, bool isFolder)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(path)) return;
                query = query.Trim();
                lock (Gate)
                {
                    if (entries == null) entries = new List<SearchHistoryEntry>();
                    SearchHistoryEntry hit = null;
                    foreach (var e in entries)
                    {
                        if (string.Equals(e.Query, query, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) { hit = e; break; }
                    }
                    if (hit == null)
                    {
                        hit = new SearchHistoryEntry();
                        hit.Query = query;
                        hit.Path = path;
                        hit.Name = name;
                        hit.IsFolder = isFolder;
                        hit.Count = 0;
                        entries.Add(hit);
                    }
                    hit.Count++;
                    hit.LastUsed = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    hit.Name = name;
                    if (entries.Count > MaxEntries) entries.RemoveRange(0, entries.Count - MaxEntries);
                }
            }
            catch (Exception ex) { AppLog.Write("SearchHistory.Record", ex); }
        }

        // Score used for the "past search" list: often and recently clicked first.
        public static List<SearchHistoryEntry> Top(int n)
        {
            var res = new List<SearchHistoryEntry>();
            lock (Gate)
            {
                if (entries == null) return res;
                var scored = new List<KeyValuePair<double, SearchHistoryEntry>>();
                foreach (var e in entries)
                {
                    double ageDays = 1;
                    DateTime t;
                    if (!string.IsNullOrEmpty(e.LastUsed) && DateTime.TryParse(e.LastUsed, out t))
                        ageDays = Math.Max(0.25, (DateTime.Now - t).TotalDays);
                    scored.Add(new KeyValuePair<double, SearchHistoryEntry>(e.Count / ageDays, e));
                }
                scored.Sort(delegate(KeyValuePair<double, SearchHistoryEntry> a, KeyValuePair<double, SearchHistoryEntry> b)
                {
                    return b.Key.CompareTo(a.Key);
                });
                for (int i = 0; i < scored.Count && i < n; i++) res.Add(scored[i].Value);
            }
            return res;
        }

        // Ranking boost for a live search: how often this exact query led to this
        // exact item. Thread-safe (called from the search worker).
        public static int Boost(string queryLower, string path)
        {
            try
            {
                if (string.IsNullOrEmpty(queryLower) || string.IsNullOrEmpty(path)) return 0;
                lock (Gate)
                {
                    if (entries == null) return 0;
                    foreach (var e in entries)
                    {
                        if (string.Equals(e.Query, queryLower, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase))
                            return Math.Min(e.Count, 5);
                    }
                }
            }
            catch { }
            return 0;
        }

        public static int Count()
        {
            lock (Gate) { return entries == null ? 0 : entries.Count; }
        }

        // Deletes one remembered pair (query -> item) and saves. Returns true
        // when the pair existed. UI thread only.
        public static bool Remove(string query, string path)
        {
            bool removed = false;
            try
            {
                if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(path)) return false;
                lock (Gate)
                {
                    if (entries == null) return false;
                    for (int i = 0; i < entries.Count; i++)
                    {
                        if (string.Equals(entries[i].Query, query, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(entries[i].Path, path, StringComparison.OrdinalIgnoreCase))
                        {
                            entries.RemoveAt(i);
                            removed = true;
                            break;
                        }
                    }
                }
                if (removed) Save();
            }
            catch (Exception ex) { AppLog.Write("SearchHistory.Remove", ex); }
            return removed;
        }

        public static void Clear()
        {
            lock (Gate) { entries = new List<SearchHistoryEntry>(); }
            Save();
        }
    }
}
