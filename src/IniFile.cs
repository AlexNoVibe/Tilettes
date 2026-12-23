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

        // Reads an exact raw value from the ini file without Win32
        // GetPrivateProfileString's quote stripping or 255-char truncation.
        // Needed for command templates like `"D:\My Tools\wt.exe" -d "%1"`.
        public string ReadRaw(string Key, string Section = "Settings")
        {
            try
            {
                if (!File.Exists(Path)) return null;
                string targetSection = "[" + Section + "]";
                string prefix = Key + "=";
                bool inSection = false;
                byte[] bytes = File.ReadAllBytes(Path);
                string text;
                if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                    text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
                else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                    text = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
                else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                    text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
                else
                {
                    try { text = new UTF8Encoding(false, true).GetString(bytes); }
                    catch { text = Encoding.Default.GetString(bytes); }
                }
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
                    if (line.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                        return line.Substring(prefix.Length);
                }
            }
            catch { }
            return null;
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
