using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace WinPanel
{
    // One rule per file type pattern: which icon to show for matching files on the panel
    // and which program to use when opening them.
    // Pattern forms: ".txt" (extension), "readme.*" / "report-*.xlsx" (name mask),
    // ".jpg / .jpeg / .png" (group of several patterns in one line).
    public class FileTypeRule
    {
        public string Extension { get; set; }
        public string IconPath { get; set; }
        public string OpenWith { get; set; }
        public string OpenArgs { get; set; }
    }

    // User-defined file type rules.
    // Icon priority on tiles: item icon (Change Icon) -> file type rule -> standard shell icon.
    // Rule priority: name masks (longest match wins) > exact extension.
    // Opening priority: custom program for the rule -> standard Windows opening.
    public static class FileTypes
    {
        public const string DefaultFilePath = "filetypes.xml";

        private class ParsedRule
        {
            public FileTypeRule Rule;
            public string[] Extensions;
            public string[] Masks;
        }

        private static readonly List<FileTypeRule> rules = new List<FileTypeRule>();
        private static readonly List<ParsedRule> parsedRules = new List<ParsedRule>();
        private static readonly Dictionary<string, Regex> wildcardCache = new Dictionary<string, Regex>();

        // ---------- pattern handling ----------

        public static List<string> SplitPatterns(string text)
        {
            var res = new List<string>();
            if (string.IsNullOrEmpty(text)) return res;
            foreach (var raw in text.Split(new char[] { '/', ';', ',' }))
            {
                string p = raw.Trim();
                if (p.Length > 0) res.Add(p);
            }
            return res;
        }

        // Normalizes one pattern. Returns null when it is not usable.
        public static string NormalizePatternPart(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return null;
            pattern = pattern.Trim().ToLowerInvariant();
            if (pattern.Length == 0 || pattern == ".") return null;
            if (pattern.IndexOf('\\') >= 0 || pattern.IndexOf(':') >= 0) return null;

            bool hasWildcard = pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0;
            if (hasWildcard)
            {
                // "*.log" is exactly the same as the extension ".log"
                if (pattern.StartsWith("*.") && pattern.IndexOf('*', 1) < 0 && pattern.IndexOf('?') < 0 &&
                    pattern.LastIndexOf('.') == 1 && pattern.Length > 2)
                    pattern = pattern.Substring(1);
                else
                    return pattern; // name mask, e.g. "readme.*" or "report-*.xlsx"
            }
            if (!pattern.StartsWith(".")) pattern = "." + pattern;
            return pattern;
        }

        // Normalizes a whole entry (several patterns may be separated by "/").
        // Returns "part1 / part2 / ..." or null when nothing valid is left.
        public static string NormalizePatternText(string text)
        {
            var parts = new List<string>();
            foreach (var raw in SplitPatterns(text))
            {
                string p = NormalizePatternPart(raw);
                if (p == null) return null;
                if (!parts.Contains(p)) parts.Add(p);
            }
            if (parts.Count == 0) return null;
            return string.Join(" / ", parts.ToArray());
        }

        private static bool HasWildcard(string pattern)
        {
            return pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0;
        }

        private static Regex GetWildcardRegex(string pattern)
        {
            Regex rx;
            if (wildcardCache.TryGetValue(pattern, out rx)) return rx;
            try
            {
                string expr = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                rx = new Regex(expr, RegexOptions.IgnoreCase);
            }
            catch
            {
                rx = null;
            }
            wildcardCache[pattern] = rx;
            return rx;
        }

        private static bool WildcardMatch(string name, string pattern)
        {
            var rx = GetWildcardRegex(pattern);
            if (rx == null) return false;
            try { return rx.IsMatch(name); } catch { return false; }
        }

        // ---------- rule lookup ----------
        // Name masks win over extensions; among masks the longest (most specific) wins.

        public static FileTypeRule GetRuleForPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                string fileName = Path.GetFileName(path);
                if (string.IsNullOrEmpty(fileName)) return null;
                string ext = Path.GetExtension(path).ToLowerInvariant();

                FileTypeRule maskRule = null;
                int maskLen = -1;
                FileTypeRule extRule = null;
                for (int i = 0; i < parsedRules.Count; i++)
                {
                    var pr = parsedRules[i];
                    var masks = pr.Masks;
                    if (masks != null)
                    {
                        for (int m = 0; m < masks.Length; m++)
                        {
                            string part = masks[m];
                            if (part.Length > maskLen && WildcardMatch(fileName, part))
                            {
                                maskRule = pr.Rule;
                                maskLen = part.Length;
                            }
                        }
                    }
                    var exts = pr.Extensions;
                    if (exts != null)
                    {
                        for (int x = 0; x < exts.Length; x++)
                        {
                            if (string.Equals(exts[x], ext, StringComparison.OrdinalIgnoreCase))
                                extRule = pr.Rule;
                        }
                    }
                }
                return maskRule != null ? maskRule : extRule;
            }
            catch { return null; }
        }

        // Returns the icon path assigned to the file type, or null.
        public static string GetIconForPath(string path)
        {
            var r = GetRuleForPath(path);
            if (r == null || string.IsNullOrEmpty(r.IconPath)) return null;
            return r.IconPath;
        }

        // ---------- list management ----------

        public static List<FileTypeRule> CloneRules()
        {
            var copy = new List<FileTypeRule>();
            foreach (var r in rules)
            {
                copy.Add(new FileTypeRule
                {
                    Extension = r.Extension,
                    IconPath = r.IconPath,
                    OpenWith = r.OpenWith,
                    OpenArgs = r.OpenArgs
                });
            }
            return copy;
        }

        public static void ReplaceAll(List<FileTypeRule> newRules)
        {
            rules.Clear();
            parsedRules.Clear();
            if (newRules == null) return;
            foreach (var r in newRules)
            {
                string norm = NormalizePatternText(r.Extension);
                if (norm == null) continue;
                r.Extension = norm;
                rules.Add(r);

                List<string> exts = null, masks = null;
                foreach (var part in SplitPatterns(norm))
                {
                    if (HasWildcard(part))
                    {
                        if (masks == null) masks = new List<string>();
                        masks.Add(part);
                        GetWildcardRegex(part);
                    }
                    else
                    {
                        if (exts == null) exts = new List<string>();
                        exts.Add(part);
                    }
                }
                parsedRules.Add(new ParsedRule
                {
                    Rule = r,
                    Extensions = exts == null ? null : exts.ToArray(),
                    Masks = masks == null ? null : masks.ToArray()
                });
            }
        }

        private static List<FileTypeRule> ReadRules(string path)
        {
            var rs = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var xr = XmlReader.Create(fs, rs))
            {
                if (xr.MoveToContent() != XmlNodeType.Element || xr.Name != "ArrayOfFileTypeRule")
                    throw new XmlException("Invalid FileTypes root element");
                var list = new List<FileTypeRule>();
                if (xr.IsEmptyElement) { xr.Read(); return list; }
                xr.ReadStartElement();
                while (xr.NodeType == XmlNodeType.Element)
                {
                    if (xr.Name == "FileTypeRule")
                    {
                        var r = new FileTypeRule();
                        if (xr.IsEmptyElement) { xr.Read(); }
                        else
                        {
                            xr.ReadStartElement();
                            while (xr.NodeType == XmlNodeType.Element)
                            {
                                switch (xr.Name)
                                {
                                    case "Extension": r.Extension = xr.ReadElementContentAsString(); break;
                                    case "IconPath": r.IconPath = xr.ReadElementContentAsString(); break;
                                    case "OpenWith": r.OpenWith = xr.ReadElementContentAsString(); break;
                                    case "OpenArgs": r.OpenArgs = xr.ReadElementContentAsString(); break;
                                    default: xr.Skip(); break;
                                }
                            }
                            xr.ReadEndElement();
                        }
                        list.Add(r);
                    }
                    else xr.Skip();
                }
                xr.ReadEndElement();
                return list;
            }
        }

        private static void WriteRules(string path, List<FileTypeRule> list)
        {
            var ws = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = XmlWriter.Create(fs, ws))
            {
                w.WriteStartDocument();
                w.WriteStartElement("ArrayOfFileTypeRule");
                if (list != null)
                {
                    foreach (var r in list)
                    {
                        if (r == null) continue;
                        w.WriteStartElement("FileTypeRule");
                        if (r.Extension != null) w.WriteElementString("Extension", r.Extension);
                        if (r.IconPath != null) w.WriteElementString("IconPath", r.IconPath);
                        if (r.OpenWith != null) w.WriteElementString("OpenWith", r.OpenWith);
                        if (r.OpenArgs != null) w.WriteElementString("OpenArgs", r.OpenArgs);
                        w.WriteEndElement();
                    }
                }
                w.WriteEndElement();
                w.WriteEndDocument();
            }
        }

        public static void Load(string path)
        {
            if (!File.Exists(path)) return;
            List<FileTypeRule> list = null;
            try
            {
                list = ReadRules(path);
            }
            catch (Exception ex)
            {
                rules.Clear();
                parsedRules.Clear();
                DataGuard.OnReadFailure(path, "FileTypes.Load", ex);
                return;
            }
            ReplaceAll(list);
        }

        public static void Save(string path)
        {
            try
            {
                WriteRules(path, rules);
            }
            catch { }
        }

        // ---------- import / export ----------

        public static void ExportTo(string path, List<FileTypeRule> list)
        {
            try
            {
                WriteRules(path, list);
            }
            catch { }
        }

        public static List<FileTypeRule> ImportFrom(string path)
        {
            try
            {
                var list = ReadRules(path);
                if (list == null) return null;
                var clean = new List<FileTypeRule>();
                foreach (var r in list)
                {
                    string norm = NormalizePatternText(r.Extension);
                    if (norm == null) continue;
                    r.Extension = norm;
                    clean.Add(r);
                }
                return clean;
            }
            catch { return null; }
        }
    }
}
