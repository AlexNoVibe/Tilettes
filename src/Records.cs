using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace WinPanel
{
    public class ShortcutItem
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int GridX { get; set; }
        public int GridY { get; set; }
        public int Size { get; set; } // Cell size for grid layout: 1 (1x1), 2 (2x2), 3 (3x3), 4 (4x4)
        public bool IsFolder { get; set; }
        public string CustomIconPath { get; set; }
        // Free-form user description; used by the panel search ("Search in descriptions").
        public string ShortDescription { get; set; }
        // Sync bookkeeping: where a mirrored Start Menu item came from ("file:C:\...",
        // "dir:...", "uwp:shell:AppsFolder\..."). Empty for normal user items.
        public string Src { get; set; }
        // UWP / Store app (launched through shell:AppsFolder, icon via the shell).
        public bool IsUwp { get; set; }
        // Per-tile background color ("aura"): "RRGGBB" hex (legacy records may
        // still carry "AARRGGBB"); empty = no aura. AuraAlpha is the tile's own
        // transparency override (alpha 30..255); 0 = follow the global setting.
        public string AuraColor { get; set; }
        public int AuraAlpha { get; set; }
        public List<ShortcutItem> Children { get; set; }

        public ShortcutItem()
        {
            Size = 2;
            GridX = -1;
            GridY = -1;
            Children = new List<ShortcutItem>();
        }

        public ShortcutItem Clone()
        {
            var copy = new ShortcutItem
            {
                Path = this.Path,
                Name = this.Name,
                X = this.X,
                Y = this.Y,
                GridX = this.GridX,
                GridY = this.GridY,
                Size = this.Size,
                IsFolder = this.IsFolder,
                CustomIconPath = this.CustomIconPath,
                ShortDescription = this.ShortDescription,
                Src = this.Src,
                IsUwp = this.IsUwp,
                AuraColor = this.AuraColor,
                AuraAlpha = this.AuraAlpha,
                Children = new List<ShortcutItem>(this.Children != null ? this.Children.Count : 0)
            };
            if (this.Children != null)
            {
                for (int i = 0; i < this.Children.Count; i++)
                {
                    var child = this.Children[i];
                    if (child != null) copy.Children.Add(child.Clone());
                }
            }
            return copy;
        }
    }

    // A named rectangular region on a grid tab that visually holds the tiles
    // dropped inside it ("grouping, not folders"): the tiles keep their own
    // grid cells, the group is only a container drawn under them. X/Y/W/H are
    // cells of the current rect; FixedW/FixedH pin an axis to a user-set size
    // (0 = auto: the axis follows the bounding box of the member tiles).
    public class TileGroup
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public int FixedW { get; set; }
        public int FixedH { get; set; }
        public string BgColor { get; set; }
        public int BgAlpha { get; set; }
        public int BorderWidth { get; set; }
        public int CornerRadius { get; set; }
        public bool KeepTileBg { get; set; }
        public string FontName { get; set; }
        public int FontSize { get; set; }
        public string FontStyle { get; set; }
        public string FontAlign { get; set; }
        public string FontColor { get; set; }

        public TileGroup()
        {
            Name = "";
            W = 8;
            H = 3;
            BorderWidth = 2;
        }

        public TileGroup Clone()
        {
            return new TileGroup
            {
                Name = this.Name,
                X = this.X,
                Y = this.Y,
                W = this.W,
                H = this.H,
                FixedW = this.FixedW,
                FixedH = this.FixedH,
                BgColor = this.BgColor,
                BgAlpha = this.BgAlpha,
                BorderWidth = this.BorderWidth,
                CornerRadius = this.CornerRadius,
                KeepTileBg = this.KeepTileBg,
                FontName = this.FontName,
                FontSize = this.FontSize,
                FontStyle = this.FontStyle,
                FontAlign = this.FontAlign,
                FontColor = this.FontColor
            };
        }
    }

    public class TabData
    {
        public string Name { get; set; }
        public bool IsGridLayout { get; set; } // True = Grid, False = Free layout
        public int Row { get; set; } // Tab bar row; tabs are placed into rows manually by dragging
        // Special tab type ("startmenu" = mirrored system Start Menu; null = normal).
        public string Kind { get; set; }
        // Per-tab button color ("RRGGBB") and alpha override (0 = global setting).
        public string TabColor { get; set; }
        public int TabAlpha { get; set; }
        // Per-tab content background color ("RRGGBB") and alpha override (0 = global setting).
        public string BgColor { get; set; }
        public int BgAlpha { get; set; }
        public List<ShortcutItem> Items { get; set; }
        // Tile groups (grid tabs only). XmlSerializer does not run constructors,
        // so records saved before groups existed deserialize with a null list.
        public List<TileGroup> Groups { get; set; }

        public TabData()
        {
            Items = new List<ShortcutItem>();
            Row = 0;
        }

        public List<TileGroup> EnsureGroups()
        {
            if (Groups == null) Groups = new List<TileGroup>();
            return Groups;
        }
    }

    public class Records
    {
        public List<TabData> Tabs { get; set; }

        public Records()
        {
            Tabs = new List<TabData>();
        }

        public static Records Load(string path)
        {
            if (!File.Exists(path))
                return GetDefaultRecords();

            try
            {
                var r = ReadFromFile(path);
                if (r.Tabs == null || r.Tabs.Count == 0) return GetDefaultRecords();
                return r;
            }
            catch (Exception ex)
            {
                // The damaged file is renamed aside (kept, not deleted), the
                // panel starts on defaults and the user is told once.
                DataGuard.OnReadFailure(path, "Records.Load", ex);
                return GetDefaultRecords();
            }
        }

        private static Records GetDefaultRecords()
        {
            var r = new Records();
            r.Tabs.Add(new TabData { Name = "Main", IsGridLayout = true });
            return r;
        }

        private static readonly object SaveTimerGate = new object();
        private static readonly object SaveFileGate = new object();
        private static System.Threading.Timer pendingSaveTimer;
        private static string pendingSavePath;
        private static Records pendingSaveInstance;
        private const int SaveDebounceMs = 250;

        public void SaveDebounced(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (SaveTimerGate)
            {
                pendingSavePath = path;
                pendingSaveInstance = this;
                if (pendingSaveTimer == null)
                    pendingSaveTimer = new System.Threading.Timer(SaveTimerCallback, null, SaveDebounceMs, System.Threading.Timeout.Infinite);
                else
                    pendingSaveTimer.Change(SaveDebounceMs, System.Threading.Timeout.Infinite);
            }
        }

        private static void SaveTimerCallback(object state)
        {
            FlushPendingSave();
        }

        public static void FlushPendingSave()
        {
            string p;
            Records inst;
            lock (SaveTimerGate)
            {
                p = pendingSavePath;
                inst = pendingSaveInstance;
                pendingSavePath = null;
                pendingSaveInstance = null;
                if (pendingSaveTimer != null)
                {
                    try { pendingSaveTimer.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite); } catch { }
                }
            }
            if (inst != null && !string.IsNullOrEmpty(p)) inst.Save(p);
        }

        public void Save(string path)
        {
            string tmp = null;
            try
            {
                lock (SaveTimerGate)
                {
                    if (pendingSaveInstance == this && string.Equals(pendingSavePath, path, StringComparison.OrdinalIgnoreCase))
                    {
                        pendingSavePath = null;
                        pendingSaveInstance = null;
                        if (pendingSaveTimer != null)
                        {
                            try { pendingSaveTimer.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite); } catch { }
                        }
                    }
                }
                lock (SaveFileGate)
                {
                    string dir = System.IO.Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    tmp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
                    var ws = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (var w = XmlWriter.Create(fs, ws))
                    {
                        w.WriteStartDocument();
                        w.WriteStartElement("Records");
                        w.WriteStartElement("Tabs");
                        if (Tabs != null)
                        {
                            foreach (var tab in Tabs)
                            {
                                if (tab == null) continue;
                                WriteTab(w, tab);
                            }
                        }
                        w.WriteEndElement(); // Tabs
                        w.WriteEndElement(); // Records
                        w.WriteEndDocument();
                    }
                    if (File.Exists(path))
                    {
                        try { File.Replace(tmp, path, null); tmp = null; }
                        catch
                        {
                            File.Copy(tmp, path, true);
                        }
                    }
                    else
                    {
                        File.Move(tmp, path);
                        tmp = null;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("Records.Save", ex);
            }
            finally
            {
                if (tmp != null)
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
        }

        private static void WriteStr(XmlWriter w, string name, string val)
        {
            if (val != null) w.WriteElementString(name, val);
        }

        private static void WriteInt(XmlWriter w, string name, int val)
        {
            w.WriteElementString(name, val.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteBool(XmlWriter w, string name, bool val)
        {
            w.WriteElementString(name, val ? "true" : "false");
        }

        private static void WriteTab(XmlWriter w, TabData tab)
        {
            w.WriteStartElement("TabData");
            WriteStr(w, "Name", tab.Name);
            WriteBool(w, "IsGridLayout", tab.IsGridLayout);
            WriteInt(w, "Row", tab.Row);
            WriteStr(w, "Kind", tab.Kind);
            WriteStr(w, "TabColor", tab.TabColor);
            WriteInt(w, "TabAlpha", tab.TabAlpha);
            WriteStr(w, "BgColor", tab.BgColor);
            WriteInt(w, "BgAlpha", tab.BgAlpha);
            if (tab.Items != null)
            {
                w.WriteStartElement("Items");
                foreach (var it in tab.Items)
                    if (it != null) WriteItem(w, it);
                w.WriteEndElement();
            }
            if (tab.Groups != null)
            {
                w.WriteStartElement("Groups");
                foreach (var g in tab.Groups)
                    if (g != null) WriteGroup(w, g);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        private static void WriteItem(XmlWriter w, ShortcutItem it)
        {
            w.WriteStartElement("ShortcutItem");
            WriteStr(w, "Path", it.Path);
            WriteStr(w, "Name", it.Name);
            WriteInt(w, "X", it.X);
            WriteInt(w, "Y", it.Y);
            WriteInt(w, "GridX", it.GridX);
            WriteInt(w, "GridY", it.GridY);
            WriteInt(w, "Size", it.Size);
            WriteBool(w, "IsFolder", it.IsFolder);
            WriteStr(w, "CustomIconPath", it.CustomIconPath);
            WriteStr(w, "ShortDescription", it.ShortDescription);
            WriteStr(w, "Src", it.Src);
            WriteBool(w, "IsUwp", it.IsUwp);
            WriteStr(w, "AuraColor", it.AuraColor);
            WriteInt(w, "AuraAlpha", it.AuraAlpha);
            if (it.Children != null)
            {
                w.WriteStartElement("Children");
                foreach (var ch in it.Children)
                    if (ch != null) WriteItem(w, ch);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }

        private static void WriteGroup(XmlWriter w, TileGroup g)
        {
            w.WriteStartElement("TileGroup");
            WriteStr(w, "Name", g.Name);
            WriteInt(w, "X", g.X);
            WriteInt(w, "Y", g.Y);
            WriteInt(w, "W", g.W);
            WriteInt(w, "H", g.H);
            WriteInt(w, "FixedW", g.FixedW);
            WriteInt(w, "FixedH", g.FixedH);
            WriteStr(w, "BgColor", g.BgColor);
            WriteInt(w, "BgAlpha", g.BgAlpha);
            WriteInt(w, "BorderWidth", g.BorderWidth);
            WriteInt(w, "CornerRadius", g.CornerRadius);
            WriteBool(w, "KeepTileBg", g.KeepTileBg);
            WriteStr(w, "FontName", g.FontName);
            WriteInt(w, "FontSize", g.FontSize);
            WriteStr(w, "FontStyle", g.FontStyle);
            WriteStr(w, "FontAlign", g.FontAlign);
            WriteStr(w, "FontColor", g.FontColor);
            w.WriteEndElement();
        }

        private static Records ReadFromFile(string path)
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
                var rec = new Records();
                if (xr.MoveToContent() != XmlNodeType.Element || xr.Name != "Records")
                    throw new XmlException("Invalid Records root element");
                if (xr.IsEmptyElement) { xr.Read(); return rec; }
                xr.ReadStartElement();
                while (xr.NodeType == XmlNodeType.Element)
                {
                    if (xr.Name == "Tabs")
                    {
                        if (xr.IsEmptyElement) { xr.Read(); }
                        else
                        {
                            xr.ReadStartElement();
                            while (xr.NodeType == XmlNodeType.Element)
                            {
                                if (xr.Name == "TabData") rec.Tabs.Add(ReadTab(xr));
                                else xr.Skip();
                            }
                            xr.ReadEndElement();
                        }
                    }
                    else
                    {
                        xr.Skip();
                    }
                }
                xr.ReadEndElement();
                return rec;
            }
        }

        private static string ReadStr(XmlReader xr)
        {
            return xr.ReadElementContentAsString();
        }

        private static int ReadInt(XmlReader xr)
        {
            return XmlConvert.ToInt32(xr.ReadElementContentAsString());
        }

        private static bool ReadBool(XmlReader xr)
        {
            return XmlConvert.ToBoolean(xr.ReadElementContentAsString());
        }

        private static TabData ReadTab(XmlReader xr)
        {
            var tab = new TabData();
            if (xr.IsEmptyElement) { xr.Read(); return tab; }
            xr.ReadStartElement();
            while (xr.NodeType == XmlNodeType.Element)
            {
                switch (xr.Name)
                {
                    case "Name": tab.Name = ReadStr(xr); break;
                    case "IsGridLayout": tab.IsGridLayout = ReadBool(xr); break;
                    case "Row": tab.Row = ReadInt(xr); break;
                    case "Kind": tab.Kind = ReadStr(xr); break;
                    case "TabColor": tab.TabColor = ReadStr(xr); break;
                    case "TabAlpha": tab.TabAlpha = ReadInt(xr); break;
                    case "BgColor": tab.BgColor = ReadStr(xr); break;
                    case "BgAlpha": tab.BgAlpha = ReadInt(xr); break;
                    case "Items":
                        tab.Items = ReadItemList(xr);
                        break;
                    case "Groups":
                        tab.Groups = ReadGroupList(xr);
                        break;
                    default: xr.Skip(); break;
                }
            }
            xr.ReadEndElement();
            return tab;
        }

        private static List<ShortcutItem> ReadItemList(XmlReader xr)
        {
            var list = new List<ShortcutItem>();
            if (xr.IsEmptyElement) { xr.Read(); return list; }
            xr.ReadStartElement();
            while (xr.NodeType == XmlNodeType.Element)
            {
                if (xr.Name == "ShortcutItem") list.Add(ReadItem(xr));
                else xr.Skip();
            }
            xr.ReadEndElement();
            return list;
        }

        private static ShortcutItem ReadItem(XmlReader xr)
        {
            var it = new ShortcutItem();
            if (xr.IsEmptyElement) { xr.Read(); return it; }
            xr.ReadStartElement();
            while (xr.NodeType == XmlNodeType.Element)
            {
                switch (xr.Name)
                {
                    case "Path": it.Path = ReadStr(xr); break;
                    case "Name": it.Name = ReadStr(xr); break;
                    case "X": it.X = ReadInt(xr); break;
                    case "Y": it.Y = ReadInt(xr); break;
                    case "GridX": it.GridX = ReadInt(xr); break;
                    case "GridY": it.GridY = ReadInt(xr); break;
                    case "Size": it.Size = ReadInt(xr); break;
                    case "IsFolder": it.IsFolder = ReadBool(xr); break;
                    case "CustomIconPath": it.CustomIconPath = ReadStr(xr); break;
                    case "ShortDescription": it.ShortDescription = ReadStr(xr); break;
                    case "Src": it.Src = ReadStr(xr); break;
                    case "IsUwp": it.IsUwp = ReadBool(xr); break;
                    case "AuraColor": it.AuraColor = ReadStr(xr); break;
                    case "AuraAlpha": it.AuraAlpha = ReadInt(xr); break;
                    case "Children": it.Children = ReadItemList(xr); break;
                    default: xr.Skip(); break;
                }
            }
            xr.ReadEndElement();
            return it;
        }

        private static List<TileGroup> ReadGroupList(XmlReader xr)
        {
            var list = new List<TileGroup>();
            if (xr.IsEmptyElement) { xr.Read(); return list; }
            xr.ReadStartElement();
            while (xr.NodeType == XmlNodeType.Element)
            {
                if (xr.Name == "TileGroup") list.Add(ReadGroup(xr));
                else xr.Skip();
            }
            xr.ReadEndElement();
            return list;
        }

        private static TileGroup ReadGroup(XmlReader xr)
        {
            var g = new TileGroup();
            if (xr.IsEmptyElement) { xr.Read(); return g; }
            xr.ReadStartElement();
            while (xr.NodeType == XmlNodeType.Element)
            {
                switch (xr.Name)
                {
                    case "Name": g.Name = ReadStr(xr); break;
                    case "X": g.X = ReadInt(xr); break;
                    case "Y": g.Y = ReadInt(xr); break;
                    case "W": g.W = ReadInt(xr); break;
                    case "H": g.H = ReadInt(xr); break;
                    case "FixedW": g.FixedW = ReadInt(xr); break;
                    case "FixedH": g.FixedH = ReadInt(xr); break;
                    case "BgColor": g.BgColor = ReadStr(xr); break;
                    case "BgAlpha": g.BgAlpha = ReadInt(xr); break;
                    case "BorderWidth": g.BorderWidth = ReadInt(xr); break;
                    case "CornerRadius": g.CornerRadius = ReadInt(xr); break;
                    case "KeepTileBg": g.KeepTileBg = ReadBool(xr); break;
                    case "FontName": g.FontName = ReadStr(xr); break;
                    case "FontSize": g.FontSize = ReadInt(xr); break;
                    case "FontStyle": g.FontStyle = ReadStr(xr); break;
                    case "FontAlign": g.FontAlign = ReadStr(xr); break;
                    case "FontColor": g.FontColor = ReadStr(xr); break;
                    default: xr.Skip(); break;
                }
            }
            xr.ReadEndElement();
            return g;
        }
    }
}
