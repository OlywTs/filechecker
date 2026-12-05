using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace FileArchaeologist
{
    // ── 扫描器 ────────────────────────────────────────
    class Scanner
    {
        public volatile bool Cancelled;
        public long Scanned;
        public string Current = "";

        static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "AppData", "node_modules", ".git", "Temp", "tmp", "__pycache__",
            ".venv", "venv", "site-packages", ".cache", "Cache", "Caches",
            "$RECYCLE.BIN", "System Volume Information", "WinSxS",
            "Windows", "Program Files", "Program Files (x86)", "ProgramData",
            "Recovery", "PerfLogs", ".gradle", ".nuget", ".m2", "packages"
        };

        string _root;
        long _minSize;                          // >0 表示只收集不小于该字节数的大文件
        object _sync = new object();
        Queue<string> _q = new Queue<string>();
        int _pending;

        public Scanner(string root, long minSize = 0) { _root = root; _minSize = minSize; }

        public ScanResult Run()
        {
            int workers = Math.Max(2, Math.Min(8, Environment.ProcessorCount));
            var states = new WorkerState[workers];
            var threads = new Thread[workers];

            lock (_sync) { _q.Enqueue(_root); _pending = 1; }

            for (int i = 0; i < workers; i++)
            {
                states[i] = new WorkerState();
                threads[i] = new Thread(new ParameterizedThreadStart(DoWork));
                threads[i].IsBackground = true;
                threads[i].Start(states[i]);
            }
            for (int i = 0; i < workers; i++) threads[i].Join();

            var result = new ScanResult();
            result.Root = _root;
            result.ScanTime = DateTime.Now;

            foreach (var st in states)
            {
                foreach (var kv in st.Days)
                {
                    DayBucket dst;
                    if (!result.Days.TryGetValue(kv.Key, out dst))
                    {
                        dst = new DayBucket();
                        dst.Day = kv.Key;
                        result.Days[kv.Key] = dst;
                    }
                    var src = kv.Value;
                    dst.Count += src.Count;
                    dst.Bytes += src.Bytes;
                    for (int i = 0; i < 10; i++) dst.Types[i] += src.Types[i];
                    int room = 400 - dst.Items.Count;
                    if (room > 0)
                    {
                        int n = Math.Min(room, src.Items.Count);
                        for (int i = 0; i < n; i++) dst.Items.Add(src.Items[i]);
                    }
                }
                result.Oldest.AddRange(st.Oldest);
                result.Biggest.AddRange(st.Biggest);
            }

            result.Oldest.Sort(CompareOld);
            if (result.Oldest.Count > 20) result.Oldest.RemoveRange(20, result.Oldest.Count - 20);
            result.Biggest.Sort(CompareBig);
            if (result.Biggest.Count > 20) result.Biggest.RemoveRange(20, result.Biggest.Count - 20);

            if (_minSize > 0)
            {
                var big = new List<FileItem>();
                foreach (var st in states) big.AddRange(st.BigFiles);
                big.Sort(CompareBig);
                if (big.Count > 2000) big.RemoveRange(2000, big.Count - 2000);
                result.BigFiles = big;
            }

            foreach (var kv in result.Days)
            {
                result.TotalFiles += kv.Value.Count;
                result.TotalBytes += kv.Value.Bytes;
            }
            if (Cancelled) return null;
            return result;
        }

        static int CompareOld(FileItem a, FileItem b) { return a.MTime.CompareTo(b.MTime); }
        static int CompareBig(FileItem a, FileItem b) { return b.Size.CompareTo(a.Size); }

        void DoWork(object o)
        {
            var st = (WorkerState)o;
            while (true)
            {
                if (Cancelled) return;
                string dir = null;
                lock (_sync)
                {
                    while (_q.Count == 0 && _pending > 0) Monitor.Wait(_sync, 30);
                    if (_q.Count == 0 && _pending == 0) return;
                    if (_q.Count > 0) dir = _q.Dequeue();
                }
                if (dir == null) continue;
                try { ProcessDir(dir, st); }
                catch { }
                lock (_sync)
                {
                    _pending--;
                    if (_pending == 0) Monitor.PulseAll(_sync);
                }
            }
        }

        void ProcessDir(string dir, WorkerState st)
        {
            if (Cancelled) return;
            Current = dir;

            DirectoryInfo di;
            try { di = new DirectoryInfo(dir); } catch { return; }
            if (!di.Exists) return;

            try
            {
                foreach (var f in di.EnumerateFiles())
                {
                    if (Cancelled) return;
                    try
                    {
                        long len = f.Length;
                        DateTime mt = f.LastWriteTime;
                        if (mt > DateTime.Now) mt = DateTime.Now;   // 未来时间戳统一压到今天
                        string ext = System.IO.Path.GetExtension(f.Name);
                        int type = Types.Classify(ext);

                        if (_minSize > 0)
                        {
                            if (len >= _minSize)
                            {
                                var it = new FileItem();
                                it.Path = f.FullName; it.Size = len; it.MTime = mt; it.Type = type;
                                st.BigFiles.Add(it);
                            }
                            Interlocked.Increment(ref Scanned);
                            continue;
                        }

                        int day = mt.Year * 10000 + mt.Month * 100 + mt.Day;

                        DayBucket b;
                        if (!st.Days.TryGetValue(day, out b))
                        {
                            b = new DayBucket();
                            b.Day = day;
                            st.Days[day] = b;
                        }
                        b.Count++;
                        b.Bytes += len;
                        b.Types[type]++;

                        if (b.Items.Count < 400)
                        {
                            var it = new FileItem();
                            it.Path = f.FullName;
                            it.Size = len;
                            it.MTime = mt;
                            it.Type = type;
                            b.Items.Add(it);
                        }
                        if (st.Oldest.Count < 20 || mt < st.Oldest[st.Oldest.Count - 1].MTime)
                        {
                            var it = new FileItem();
                            it.Path = f.FullName; it.Size = len; it.MTime = mt; it.Type = type;
                            st.Oldest.Add(it);
                            st.Oldest.Sort(CompareOld);
                            if (st.Oldest.Count > 20) st.Oldest.RemoveAt(st.Oldest.Count - 1);
                        }
                        if (st.Biggest.Count < 20 || len > st.Biggest[st.Biggest.Count - 1].Size)
                        {
                            var it = new FileItem();
                            it.Path = f.FullName; it.Size = len; it.MTime = mt; it.Type = type;
                            st.Biggest.Add(it);
                            st.Biggest.Sort(CompareBig);
                            if (st.Biggest.Count > 20) st.Biggest.RemoveAt(st.Biggest.Count - 1);
                        }
                        Interlocked.Increment(ref Scanned);
                    }
                    catch { }
                }
            }
            catch { }

            List<string> subs = new List<string>();
            try
            {
                foreach (var d in di.EnumerateDirectories())
                {
                    if (Cancelled) return;
                    try
                    {
                        if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        if (SkipDirs.Contains(d.Name)) continue;
                        subs.Add(d.FullName);
                    }
                    catch { }
                }
            }
            catch { }

            if (subs.Count > 0)
            {
                lock (_sync)
                {
                    for (int i = 0; i < subs.Count; i++) { _q.Enqueue(subs[i]); _pending++; }
                    Monitor.PulseAll(_sync);
                }
            }
        }
    }
}
