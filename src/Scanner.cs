using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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
                    for (int i = 0; i < 10; i++) dst.TypeBytes[i] += src.TypeBytes[i];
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

        // ── 用 FindFirstFileExW 一次枚举拿齐名字/大小/时间 ──────────────
        // FileInfo 每个文件要打好几次 syscall，换成一次枚举能快一倍以上。
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WIN32_FIND_DATAW
        {
            public uint dwFileAttributes;
            public uint ftCreationTimeLow, ftCreationTimeHigh;
            public uint ftLastAccessTimeLow, ftLastAccessTimeHigh;
            public uint ftLastWriteTimeLow, ftLastWriteTimeHigh;
            public uint nFileSizeHigh, nFileSizeLow;
            public uint dwReserved0, dwReserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string cFileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string cAlternateFileName;
        }

        const int FindExInfoBasic = 1;
        const int FIND_FIRST_EX_LARGE_FETCH = 2;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string lpFileName, int fInfoLevelId,
            out WIN32_FIND_DATAW lpFindFileData, int fSearchOp, IntPtr lpSearchFilter, int dwAdditionalFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr hFindFile, out WIN32_FIND_DATAW lpFindFileData);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool FindClose(IntPtr hFindFile);

        const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
        const uint FILE_ATTRIBUTE_REPARSE_POINT = 0x400;

        static void InsertOldest(List<FileItem> list, FileItem it)
        {
            int i = list.Count;
            while (i > 0 && list[i - 1].MTime > it.MTime) i--;
            list.Insert(i, it);
            if (list.Count > 20) list.RemoveAt(list.Count - 1);
        }

        static void InsertBiggest(List<FileItem> list, FileItem it)
        {
            int i = list.Count;
            while (i > 0 && list[i - 1].Size < it.Size) i--;
            list.Insert(i, it);
            if (list.Count > 20) list.RemoveAt(list.Count - 1);
        }

        void ProcessDir(string dir, WorkerState st)
        {
            if (Cancelled) return;
            Current = dir;

            string pattern = "\\\\?\\" + dir + "\\*";
            WIN32_FIND_DATAW fd;
            IntPtr h = FindFirstFileExW(pattern, FindExInfoBasic, out fd,
                                       0, IntPtr.Zero, FIND_FIRST_EX_LARGE_FETCH);
            if (h == new IntPtr(-1)) return;

            var subs = new List<string>();
            DateTime now = DateTime.Now;
            try
            {
                while (true)
                {
                    if (Cancelled) return;
                    string name = fd.cFileName;
                    if (name == "." || name == "..")
                    {
                        if (!FindNextFileW(h, out fd)) break;
                        continue;
                    }

                    bool isDir = (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0;
                    bool isLink = (fd.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0;

                    if (isDir)
                    {
                        if (!isLink && !SkipDirs.Contains(name))
                            subs.Add(dir + "\\" + name);
                    }
                    else if (!isLink)
                    {
                        long len = ((long)fd.nFileSizeHigh << 32) | fd.nFileSizeLow;
                        long ft = ((long)fd.ftLastWriteTimeHigh << 32) | fd.ftLastWriteTimeLow;
                        DateTime mt = DateTime.FromFileTimeUtc(ft).ToLocalTime();
                        if (mt > now) mt = now;
                        string ext = System.IO.Path.GetExtension(name);
                        int type = Types.Classify(ext);

                        if (_minSize > 0)
                        {
                            if (len >= _minSize)
                            {
                                var it = new FileItem();
                                it.Path = dir + "\\" + name;
                                it.Size = len; it.MTime = mt; it.Type = type;
                                st.BigFiles.Add(it);
                            }
                        }
                        else
                        {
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
                            b.TypeBytes[type] += len;

                            if (b.Items.Count < 400)
                            {
                                var it = new FileItem();
                                it.Path = dir + "\\" + name;
                                it.Size = len; it.MTime = mt; it.Type = type;
                                b.Items.Add(it);
                            }
                            if (st.Oldest.Count < 20 || mt < st.Oldest[st.Oldest.Count - 1].MTime)
                            {
                                var it = new FileItem();
                                it.Path = dir + "\\" + name;
                                it.Size = len; it.MTime = mt; it.Type = type;
                                InsertOldest(st.Oldest, it);
                            }
                            if (st.Biggest.Count < 20 || len > st.Biggest[st.Biggest.Count - 1].Size)
                            {
                                var it = new FileItem();
                                it.Path = dir + "\\" + name;
                                it.Size = len; it.MTime = mt; it.Type = type;
                                InsertBiggest(st.Biggest, it);
                            }
                        }
                        Interlocked.Increment(ref Scanned);
                    }

                    if (!FindNextFileW(h, out fd)) break;
                }
            }
            catch { }
            finally { FindClose(h); }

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
