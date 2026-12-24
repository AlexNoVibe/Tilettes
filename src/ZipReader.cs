using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace WinPanel
{
    // Minimal ZIP reader paired with ZipWriter: parses the central directory,
    // inflates method-8 entries with DeflateStream and copies method-0 (stored)
    // entries byte for byte, verifying CRC32. Built only on what the stock
    // .NET Framework 4 compiler ships, same constraint as ZipWriter.
    // It reads standard archives, so Explorer-made zips of our backups work too.
    public static class ZipReader
    {
        public class Entry
        {
            public string Name;      // archive-relative, '/' separators
            public long Size;        // uncompressed size
            public uint Crc;
            internal ushort Method;
            internal long LocalHeaderOffset;
            internal long LocalCompSize;   // compressed size from the central dir
        }

        // Reusable streaming archive handle: opens the zip once, reads only the
        // tail/central directory, and extracts entries sequentially via seeking.
        public sealed class Session : IDisposable
        {
            private FileStream fs;
            private readonly byte[] hdrBuf = new byte[30];
            private readonly byte[] ioBuf = new byte[32768];
            public readonly List<Entry> Entries;

            internal Session(FileStream fs, List<Entry> entries)
            {
                this.fs = fs;
                this.Entries = entries;
            }

            public void Extract(Entry entry, string destPath)
            {
                if (fs == null) throw new ObjectDisposedException("ZipReader.Session");
                if (entry == null) throw new ArgumentNullException("entry");
                long fileLen = fs.Length;
                long p = entry.LocalHeaderOffset;
                if (p < 0 || p + 30 > fileLen)
                    throw new IOException("Broken zip entry: " + entry.Name);

                fs.Seek(p, SeekOrigin.Begin);
                ReadExact(fs, hdrBuf, 0, 30);
                if (BitConverter.ToUInt32(hdrBuf, 0) != 0x04034b50)
                    throw new IOException("Broken zip entry: " + entry.Name);

                ushort nameLen = BitConverter.ToUInt16(hdrBuf, 26);
                ushort extraLen = BitConverter.ToUInt16(hdrBuf, 28);
                long dataStart = p + 30 + nameLen + extraLen;
                long compSize = entry.LocalCompSize;
                if (compSize < 0 || dataStart < 0 || dataStart + compSize > fileLen)
                    throw new IOException("Truncated zip entry: " + entry.Name);

                string fullDest = Path.GetFullPath(destPath);
                string dir = Path.GetDirectoryName(fullDest);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmpPath = fullDest + ".tmp." + Guid.NewGuid().ToString("N").Substring(0, 8);

                uint crc = 0xFFFFFFFF;
                long written = 0;
                try
                {
                    using (var outFs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Seek(dataStart, SeekOrigin.Begin);
                        if (entry.Method == 0)
                        {
                            long rem = compSize;
                            while (rem > 0)
                            {
                                int want = rem > ioBuf.Length ? ioBuf.Length : (int)rem;
                                int got = fs.Read(ioBuf, 0, want);
                                if (got <= 0) throw new IOException("Truncated zip entry: " + entry.Name);
                                crc = ZipWriter.Crc32Update(crc, ioBuf, 0, got);
                                outFs.Write(ioBuf, 0, got);
                                written += got;
                                rem -= got;
                            }
                            if (written != entry.Size)
                                throw new IOException("Bad stored size: " + entry.Name);
                        }
                        else if (entry.Method == 8)
                        {
                            using (var src = new BoundedReadStream(fs, compSize))
                            using (var ds = new DeflateStream(src, CompressionMode.Decompress, true))
                            {
                                int got;
                                while ((got = ds.Read(ioBuf, 0, ioBuf.Length)) > 0)
                                {
                                    crc = ZipWriter.Crc32Update(crc, ioBuf, 0, got);
                                    outFs.Write(ioBuf, 0, got);
                                    written += got;
                                }
                            }
                            if (written != entry.Size)
                                throw new IOException("Bad inflate size: " + entry.Name);
                        }
                        else
                        {
                            throw new IOException("Unsupported zip method " + entry.Method + ": " + entry.Name);
                        }
                    }

                    if ((crc ^ 0xFFFFFFFF) != entry.Crc)
                        throw new IOException("CRC mismatch: " + entry.Name);

                    if (File.Exists(fullDest))
                        File.Replace(tmpPath, fullDest, null, true);
                    else
                        File.Move(tmpPath, fullDest);
                }
                catch
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                    throw;
                }
            }

            public void Dispose()
            {
                if (fs != null)
                {
                    try { fs.Dispose(); } catch { }
                    fs = null;
                }
            }
        }

        private sealed class BoundedReadStream : Stream
        {
            private readonly Stream inner;
            private long remaining;

            public BoundedReadStream(Stream inner, long length)
            {
                this.inner = inner;
                this.remaining = length;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (remaining <= 0) return 0;
                int want = remaining < count ? (int)remaining : count;
                int got = inner.Read(buffer, offset, want);
                remaining -= got;
                return got;
            }
        }

        private static void ReadExact(Stream s, byte[] buf, int offset, int count)
        {
            int pos = 0;
            while (pos < count)
            {
                int n = s.Read(buf, offset + pos, count - pos);
                if (n <= 0) throw new EndOfStreamException("Unexpected end of zip archive");
                pos += n;
            }
        }

        // Opens a zip archive once and parses its central directory from disk.
        public static Session Open(string zipPath)
        {
            FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                long fileLen = fs.Length;
                if (fileLen < 22) throw new IOException("Not a zip archive");

                int tailLen = (int)Math.Min(fileLen, 256);
                byte[] tail = new byte[tailLen];
                fs.Seek(fileLen - tailLen, SeekOrigin.Begin);
                ReadExact(fs, tail, 0, tailLen);

                long eocd = FindEocd(tail);
                if (eocd < 0 && fileLen > 256)
                {
                    tailLen = (int)Math.Min(fileLen, 22 + 65535);
                    tail = new byte[tailLen];
                    fs.Seek(fileLen - tailLen, SeekOrigin.Begin);
                    ReadExact(fs, tail, 0, tailLen);
                    eocd = FindEocd(tail);
                }
                if (eocd < 0) throw new IOException("Not a zip archive");

                ushort count = BitConverter.ToUInt16(tail, (int)eocd + 10);
                uint dirSize = BitConverter.ToUInt32(tail, (int)eocd + 12);
                uint dirStart = BitConverter.ToUInt32(tail, (int)eocd + 16);
                if ((long)dirStart + dirSize > fileLen || dirSize > int.MaxValue) throw new IOException("Corrupt zip central directory");

                byte[] dirBuf = new byte[dirSize];
                fs.Seek(dirStart, SeekOrigin.Begin);
                ReadExact(fs, dirBuf, 0, (int)dirSize);

                var res = new List<Entry>(count);
                long pos = 0;
                long end = dirSize;
                for (int i = 0; i < count && pos + 46 <= end; i++)
                {
                    if (BitConverter.ToUInt32(dirBuf, (int)pos) != 0x02014b50) break;
                    ushort flags = BitConverter.ToUInt16(dirBuf, (int)pos + 8);
                    ushort method = BitConverter.ToUInt16(dirBuf, (int)pos + 10);
                    uint crc = BitConverter.ToUInt32(dirBuf, (int)pos + 16);
                    uint compSize = BitConverter.ToUInt32(dirBuf, (int)pos + 20);
                    uint uncompSize = BitConverter.ToUInt32(dirBuf, (int)pos + 24);
                    ushort nameLen = BitConverter.ToUInt16(dirBuf, (int)pos + 28);
                    ushort extraLen = BitConverter.ToUInt16(dirBuf, (int)pos + 30);
                    ushort commentLen = BitConverter.ToUInt16(dirBuf, (int)pos + 32);
                    uint localOffset = BitConverter.ToUInt32(dirBuf, (int)pos + 42);
                    if (pos + 46 + nameLen > end) break;

                    var e = new Entry();
                    e.Name = DecodeName(dirBuf, pos + 46, nameLen, flags);
                    e.Size = uncompSize;
                    e.Crc = crc;
                    e.Method = method;
                    e.LocalHeaderOffset = localOffset;
                    e.LocalCompSize = compSize;
                    res.Add(e);

                    pos += 46 + nameLen + extraLen + commentLen;
                }
                return new Session(fs, res);
            }
            catch
            {
                fs.Dispose();
                throw;
            }
        }

        // Lists all entries; throws on a file that is not a zip at all.
        public static List<Entry> List(string zipPath)
        {
            using (var s = Open(zipPath))
                return s.Entries;
        }

        // Decompresses one entry (from List()) to destPath, overwriting it.
        // Throws when the data is corrupt (CRC mismatch).
        public static void Extract(string zipPath, Entry entry, string destPath)
        {
            using (var s = Open(zipPath))
                s.Extract(entry, destPath);
        }

        internal static long FindEocd(byte[] buf)
        {
            // EOCD is at least 22 bytes; the comment can add up to 65535.
            long min = Math.Max(0, buf.Length - 22 - 65535);
            for (long i = buf.Length - 22; i >= min; i--)
                if (buf[i] == 0x50 && buf[i + 1] == 0x4b && buf[i + 2] == 0x05 && buf[i + 3] == 0x06)
                    return i;
            return -1;
        }

        private static string DecodeName(byte[] buf, long pos, int len, ushort flags)
        {
            if ((flags & 0x0800) != 0) return Encoding.UTF8.GetString(buf, (int)pos, len);
            // Names without the UTF-8 flag are codepage-437 by zip spec; our own
            // writer always sets the flag, this branch only covers foreign zips.
            try { return Encoding.GetEncoding(437).GetString(buf, (int)pos, len); }
            catch { return Encoding.UTF8.GetString(buf, (int)pos, len); }
        }
    }
}
