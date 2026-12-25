using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace WinPanel
{
    // Minimal ZIP writer (deflate + CRC32) built only on what the stock
    // .NET Framework 4 compiler ships: DeflateStream from System.IO.Compression.
    // Produces a standard archive readable by Explorer / PowerShell / tar.
    public static class ZipWriter
    {
        private class Entry
        {
            public string Name;      // archive-relative name, '/' separators
            public long Offset;      // offset of the local header
            public uint Crc;
            public long Compressed;
            public long Uncompressed;
        }

        private static volatile uint[] crcTable;

        private static uint[] EnsureCrcTable()
        {
            uint[] table = crcTable;
            if (table == null)
            {
                table = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                    table[i] = c;
                }
                crcTable = table;
            }
            return table;
        }

        internal static uint Crc32Update(uint crc, byte[] buf, int offset, int count)
        {
            uint[] table = EnsureCrcTable();
            int end = offset + count;
            for (int i = offset; i < end; i++) crc = table[(crc ^ buf[i]) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        // Shared with ZipReader for CRC verification of restored entries.
        internal static uint Crc32(byte[] buf, int len)
        {
            return Crc32Update(0xFFFFFFFF, buf, 0, len) ^ 0xFFFFFFFF;
        }

        // files: pairs of (entry name inside the archive, source file path).
        // Missing sources are skipped; on any error the archive may end up
        // partial but never corrupted.
        public static bool Create(string zipPath, IList<KeyValuePair<string, string>> files)
        {
            var entries = new List<Entry>();
            try
            {
                string dir = Path.GetDirectoryName(zipPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                using (var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
                {
                    foreach (var kv in files)
                    {
                        try
                        {
                            if (!File.Exists(kv.Value)) continue;
                            WriteEntry(fs, kv.Key, kv.Value, entries);
                        }
                        catch (Exception ex) { AppLog.Write("ZipWriter entry " + kv.Key, ex); }
                    }
                    WriteCentralDirectory(fs, entries);
                }
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("ZipWriter.Create " + zipPath, ex);
                try { File.Delete(zipPath); } catch { }
                return false;
            }
        }

        private static readonly HashSet<string> AlreadyCompressedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp", ".gif", ".zip", ".7z", ".rar",
            ".gz", ".bz2", ".xz", ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm"
        };

        internal static bool ShouldSkipDeflate(string entryName)
        {
            if (string.IsNullOrEmpty(entryName)) return false;
            string ext = Path.GetExtension(entryName);
            return !string.IsNullOrEmpty(ext) && AlreadyCompressedExts.Contains(ext);
        }

        private static void WriteEntry(Stream fs, string entryName, string sourcePath, List<Entry> entries)
        {
            byte[] data = File.ReadAllBytes(sourcePath);
            uint crc = Crc32(data, data.Length);

            string normName = entryName.Replace('\\', '/');
            byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes(normName);
            long offset = fs.Position;

            var e = new Entry();
            e.Name = normName;
            e.Offset = offset;
            e.Crc = crc;
            e.Uncompressed = data.Length;

            byte[] compressed = null;
            bool deflate = false;
            if (data.Length > 0 && !ShouldSkipDeflate(normName))
            {
                using (var ms = new MemoryStream())
                {
                    using (var ds = new DeflateStream(ms, CompressionMode.Compress, true))
                    {
                        ds.Write(data, 0, data.Length);
                    }
                    compressed = ms.ToArray();
                    deflate = compressed.Length < data.Length;
                }
            }
            e.Compressed = deflate ? compressed.Length : data.Length;

            BinaryWriter w = new BinaryWriter(fs);
            w.Write(0x04034b50u);            // local file header signature
            w.Write((ushort)20);             // version needed
            w.Write((ushort)0x0800);         // flags: UTF-8 names
            w.Write((ushort)(deflate ? (ushort)8 : (ushort)0)); // method
            w.Write((ushort)0); w.Write((ushort)0);             // time, date
            w.Write(crc);
            w.Write((uint)e.Compressed);
            w.Write((uint)e.Uncompressed);
            w.Write((ushort)nameBytes.Length);
            w.Write((ushort)0);              // extra len
            w.Write(nameBytes);
            if (deflate) w.Write(compressed); else w.Write(data);
            w.Flush();
            entries.Add(e);
        }

        private static void WriteCentralDirectory(Stream fs, List<Entry> entries)
        {
            long dirStart = fs.Position;
            BinaryWriter w = new BinaryWriter(fs);
            foreach (var e in entries)
            {
                byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes(e.Name);
                w.Write(0x02014b50u);        // central directory header
                w.Write((ushort)20);         // version made by
                w.Write((ushort)20);         // version needed
                w.Write((ushort)0x0800);     // flags
                w.Write((ushort)(e.Compressed < e.Uncompressed ? (ushort)8 : (ushort)0));
                w.Write((ushort)0); w.Write((ushort)0);
                w.Write(e.Crc);
                w.Write((uint)e.Compressed);
                w.Write((uint)e.Uncompressed);
                w.Write((ushort)nameBytes.Length);
                w.Write((ushort)0);          // extra
                w.Write((ushort)0);          // comment
                w.Write((ushort)0);          // disk number
                w.Write((ushort)0);          // internal attrs
                w.Write(0u);                 // external attrs
                w.Write((uint)e.Offset);
                w.Write(nameBytes);
            }
            long dirSize = fs.Position - dirStart;
            w.Write(0x06054b50u);            // end of central directory
            w.Write((ushort)0); w.Write((ushort)0);
            w.Write((ushort)entries.Count);
            w.Write((ushort)entries.Count);
            w.Write((uint)dirSize);
            w.Write((uint)dirStart);
            w.Write((ushort)0);
            w.Flush();
        }
    }
}
