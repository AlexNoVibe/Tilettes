using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WinPanel
{
    public class IniFile
    {
        public string Path { get; private set; }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern long WritePrivateProfileString(string Section, string Key, string Value, string FilePath);

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern bool WritePrivateProfileSection(string Section, string Data, string FilePath);

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern int GetPrivateProfileString(string Section, string Key, string Default, StringBuilder RetVal, int Size, string FilePath);

        public IniFile(string path)
        {
            Path = new FileInfo(path).FullName;
        }

        public string Read(string Key, string Section = "Settings", string Default = "")
        {
            var RetVal = new StringBuilder(4096);
            GetPrivateProfileString(Section, Key, Default, RetVal, RetVal.Capacity, Path);
            return RetVal.ToString();
        }

        private static string DecodeIniBytes(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch { return Encoding.Default.GetString(bytes); }
        }

        // Reads an entire INI section in a single file read (preserving exact raw
        // values with quotes and >255 chars intact; callers can strip quotes when
        // needed). Duplicate keys keep the first entry, matching Win32 INI rules.
        public Dictionary<string, string> ReadSection(string Section = "Settings")
        {
            var map = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(Path)) return map;
                string targetSection = "[" + Section + "]";
                bool inSection = false;
                string text = DecodeIniBytes(File.ReadAllBytes(Path));
                string[] lines = text.Split(new char[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                foreach (string rawLine in lines)
                {
                    string line = rawLine.TrimStart('\uFEFF').Trim();
                    if (line.Length == 0 || line[0] == ';') continue;
                    if (line[0] == '[' && line[line.Length - 1] == ']')
                    {
                        inSection = string.Equals(line, targetSection, System.StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    if (!inSection) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1);
                    if (key.Length > 0 && !map.ContainsKey(key))
                        map[key] = val;
                }
            }
            catch { }
            return map;
        }

        // Emulates Win32 GetPrivateProfileString trimming/quote-stripping on a raw value.
        internal static string NormalizeIniValue(string raw)
        {
            if (raw == null) return null;
            string s = raw.Trim();
            if (s.Length >= 2 && ((s[0] == '"' && s[s.Length - 1] == '"') || (s[0] == '\'' && s[s.Length - 1] == '\'')))
                s = s.Substring(1, s.Length - 2);
            return s;
        }

        // Reads an exact raw value from the ini file without Win32
        // GetPrivateProfileString's quote stripping or 255-char truncation.
        // Needed for command templates like `"D:\My Tools\wt.exe" -d "%1"`.
        public string ReadRaw(string Key, string Section = "Settings")
        {
            string val;
            return ReadSection(Section).TryGetValue(Key, out val) ? val : null;
        }

        public void Write(string Key, string Value, string Section = "Settings")
        {
            WritePrivateProfileString(Section, Key, Value, Path);
        }

        // Replaces a whole section in a single file write. The per-key Write
        // calls each rewrite the file from scratch, and a Save built of dozens
        // of them stalls the UI thread on machines with a slow file filter
        // (antivirus): every edit-mode toggle froze for hundreds of ms.
        public void WriteSection(string Section, string[] KeyValueLines)
        {
            var sb = new StringBuilder();
            foreach (var line in KeyValueLines)
                sb.Append(line).Append('\0');
            WritePrivateProfileSection(Section, sb.ToString(), Path);
        }
    }
}
