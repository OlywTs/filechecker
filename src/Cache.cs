using System;
using System.IO;
using System.Text;

namespace FileArchaeologist
{
    // ── 缓存 ──────────────────────────────────────────
    static class Cache
    {
        public static readonly string FilePath = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FileArchaeologist", "cache.dat");

        public static ScanResult Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var lines = File.ReadAllLines(FilePath, Encoding.UTF8);
                if (lines.Length < 5) return null;
                if (lines[0] != "FA2") return null;

                var r = new ScanResult();
                r.Root = lines[1];
                r.ScanTime = new DateTime(long.Parse(lines[2]));
                r.TotalFiles = long.Parse(lines[3]);
                r.TotalBytes = long.Parse(lines[4]);

                for (int i = 5; i < lines.Length; i++)
                {
                    string ln = lines[i];
                    if (ln.Length == 0) continue;
                    string[] parts = ln.Split('\t');
                    if (parts[0] == "D" && parts.Length >= 5)
                    {
                        int day = int.Parse(parts[1]);
                        var b = new DayBucket();
                        b.Day = day;
                        b.Count = int.Parse(parts[2]);
                        b.Bytes = long.Parse(parts[3]);
                        string[] ts = parts[4].Split(',');
                        for (int k = 0; k < 10 && k < ts.Length; k++) b.Types[k] = int.Parse(ts[k]);
                        if (parts.Length >= 6)
                        {
                            string[] bs = parts[5].Split(',');
                            for (int k = 0; k < 10 && k < bs.Length; k++) b.TypeBytes[k] = long.Parse(bs[k]);
                        }
                        r.Days[day] = b;
                    }
                    else if (parts[0] == "I" && parts.Length >= 6)
                    {
                        int day = int.Parse(parts[1]);
                        DayBucket b;
                        if (!r.Days.TryGetValue(day, out b)) continue;
                        if (b.Items.Count >= 400) continue;
                        var it = new FileItem();
                        it.Size = long.Parse(parts[2]);
                        it.MTime = new DateTime(long.Parse(parts[3]));
                        it.Type = int.Parse(parts[4]);
                        it.Path = Encoding.UTF8.GetString(Convert.FromBase64String(parts[5]));
                        b.Items.Add(it);
                    }
                    else if (parts[0] == "O" && parts.Length >= 6)
                    {
                        var it = new FileItem();
                        it.Size = long.Parse(parts[2]);
                        it.MTime = new DateTime(long.Parse(parts[3]));
                        it.Type = int.Parse(parts[4]);
                        it.Path = Encoding.UTF8.GetString(Convert.FromBase64String(parts[5]));
                        r.Oldest.Add(it);
                    }
                    else if (parts[0] == "B" && parts.Length >= 6)
                    {
                        var it = new FileItem();
                        it.Size = long.Parse(parts[2]);
                        it.MTime = new DateTime(long.Parse(parts[3]));
                        it.Type = int.Parse(parts[4]);
                        it.Path = Encoding.UTF8.GetString(Convert.FromBase64String(parts[5]));
                        r.Biggest.Add(it);
                    }
                }
                return r;
            }
            catch { return null; }
        }

        public static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
        }

        public static void Save(ScanResult r)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(FilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                using (var sw = new StreamWriter(FilePath, false, new UTF8Encoding(false)))
                {
                    sw.WriteLine("FA2");
                    sw.WriteLine(r.Root);
                    sw.WriteLine(r.ScanTime.Ticks);
                    sw.WriteLine(r.TotalFiles);
                    sw.WriteLine(r.TotalBytes);

                    foreach (var kv in r.Days)
                    {
                        var b = kv.Value;
                        var sb = new StringBuilder();
                        sb.Append("D\t").Append(b.Day).Append('\t').Append(b.Count).Append('\t').Append(b.Bytes).Append('\t');
                        for (int i = 0; i < 10; i++)
                        {
                            if (i > 0) sb.Append(',');
                            sb.Append(b.Types[i]);
                        }
                        sb.Append('\t');
                        for (int i = 0; i < 10; i++)
                        {
                            if (i > 0) sb.Append(',');
                            sb.Append(b.TypeBytes[i]);
                        }
                        sw.WriteLine(sb.ToString());
                    }
                    foreach (var kv in r.Days)
                    {
                        var b = kv.Value;
                        foreach (var it in b.Items)
                            sw.WriteLine(ItemLine("I", b.Day, it));
                    }
                    foreach (var it in r.Oldest) sw.WriteLine(ItemLine("O", 0, it));
                    foreach (var it in r.Biggest) sw.WriteLine(ItemLine("B", 0, it));
                }
            }
            catch { }
        }

        static string ItemLine(string tag, int day, FileItem it)
        {
            return tag + "\t" + day + "\t" + it.Size + "\t" + it.MTime.Ticks + "\t" + it.Type + "\t" +
                   Convert.ToBase64String(Encoding.UTF8.GetBytes(it.Path));
        }
    }
}
