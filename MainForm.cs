using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace FileArchaeologist
{
    // ── 主窗口：生命周期、布局、扫描、图层构建、交互 ──
    public partial class MainForm : Form
    {
        ScanResult _data;
        List<Layer> _layers = new List<Layer>();
        bool _scanning;
        Scanner _scanner;
        Thread _scanThread;
        string _root = "";
        List<string> _roots = new List<string>();
        List<Rectangle> _chips = new List<Rectangle>();
        Rectangle _btn;
        Rectangle _btnClear;
        Rectangle _btnBig;
        bool _bigDialog;                              // 查找大文件弹窗
        Rectangle _dlgRect, _dlgInput, _dlgOk, _dlgCancel;
        Rectangle _areaTl;
        Rectangle _areaPnl;
        int _scrollY;
        int _fileScroll;
        int _selLayer = -1;
        int _selFile = -1;
        List<Band> _bands = new List<Band>();          // 连续岩石块的时间分段
        bool _pinActive;                               // 点击钉是否激活
        DateTime _pinTime;                             // 钉对应的时间
        int _contentH;
        List<int> _top = new List<int>();
        List<int> _hgt = new List<int>();
        List<int> _rowY = new List<int>();
        Bitmap _noise;
        Bitmap _strata;      // 嵌在 exe 里的岩石材质（已调成暖赭石）
        Bitmap _rockBg;      // 烘焙好的整块岩层长图（渐变+材质+层理+化石）
        int _rockBgW = -1, _rockBgH = -1;
        Bitmap _paperBg;     // 烘焙好的纸面底图（渐变+噪点）
        int _paperW = -1, _paperH = -1;
        Font _fTitle, _fHead, _fBody, _fSmall, _fMono, _fNum;
        System.Windows.Forms.Timer _tick;
        ContextMenuStrip _ctx;
        FileItem _ctxItem;
        int _dots;
        int _rowYBase;

        // 布局常量（标签列 / 列表行高）
        int _labelW = 312;        // 左侧整列宽度（随窗口宽度变化，见 LayoutAreas）
        const int RowH = 30;

        // 拖动日期判定线
        bool _drag;

        // 右栏：排序 / 类型筛选
        int _sortMode;                          // 0=大小 1=时间 2=类型
        int _typeFilter = -1;                   // -1=全部
        List<FileItem> _panel = new List<FileItem>();
        int _panelLayer = -2, _panelSort = -1, _panelType = -2;
        List<Rectangle> _sortRects = new List<Rectangle>();
        List<Rectangle> _legendRects = new List<Rectangle>();
        List<int> _legendKeys = new List<int>();

        // 左上角常驻：全盘各类文件的体积占比
        const int PlateH = 0;     // 岩层从绘图区顶端开始，占比图浮在左栏正中
        string _duRoot = "";
        long _duTotal, _duFree;
        DateTime _duAt = DateTime.MinValue;

        long[] _shareBytes = new long[10];
        long _shareTotal;
        bool _shareDirty = true;

        // 大文件查找
        bool _bigMode;                          // 是否处于大文件视图
        bool _bigScanning;
        Scanner _bigScanner;
        List<FileItem> _bigFiles = new List<FileItem>();
        string _bigThresh = "100";              // 阈值（MB）
        bool _editingBig;
        int _bigScroll;
        int _bigSel = -1;
        string _bigRoot = "";
        long _bigTotalBytes;

        public MainForm()
        {
            Text = "文件考古者";
            ClientSize = new Size(1200, 780);
            MinimumSize = new Size(920, 600);
            BackColor = P.Paper2;
            StartPosition = FormStartPosition.CenterScreen;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            // 字体一律用像素单位：任何 DPI 下尺寸一致，不会撑破按像素写死的布局
            _fTitle = new Font("Georgia", 20f, FontStyle.Regular, GraphicsUnit.Pixel);
            _fHead = new Font("Microsoft YaHei", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            _fBody = new Font("Microsoft YaHei", 12f, FontStyle.Regular, GraphicsUnit.Pixel);
            _fSmall = new Font("Microsoft YaHei", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
            _fMono = new Font("Consolas", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
            _fNum = new Font("Consolas", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel);

            _noise = MakeNoise();
            _strata = LoadStrata();
            BuildRoots();

            _ctx = new ContextMenuStrip();
            _ctx.Font = _fBody;
            _ctx.Items.Add("打开", null, delegate { if (_ctxItem != null) OpenFile(_ctxItem); });
            _ctx.Items.Add("在资源管理器中显示", null, delegate { if (_ctxItem != null) RevealFile(_ctxItem); });

            _tick = new System.Windows.Forms.Timer();
            _tick.Interval = 120;
            _tick.Tick += delegate { _dots = (_dots + 1) % 4; Invalidate(); };

            MouseWheel += OnWheel;
            MouseMove += OnMove;
            MouseDown += OnDown;
            MouseDoubleClick += OnDouble;
            Resize += delegate { LayoutAreas(); Invalidate(); };
            FormClosing += delegate
            {
                if (_scanner != null) _scanner.Cancelled = true;
                if (_bigScanner != null) _bigScanner.Cancelled = true;
                _tick.Stop();
            };

            LayoutAreas();
            TryLoadCache();
        }

        static Bitmap MakeNoise()
        {
            var bmp = new Bitmap(256, 256);
            var rnd = new Random(7);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                for (int i = 0; i < 900; i++)
                {
                    int x = rnd.Next(256), y = rnd.Next(256);
                    int a = rnd.Next(4, 14);
                    using (var br = new SolidBrush(Color.FromArgb(a, 90, 74, 50)))
                        g.FillRectangle(br, x, y, 1, 1);
                }
            }
            return bmp;
        }

        /// 载入编进 exe 的岩石材质，并把不透明度压到 58%：
        /// 低了看不出石头，高了会盖掉「越往下越深」的渐变。
        static Bitmap LoadStrata()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var s = asm.GetManifestResourceStream("FileArchaeologist.strata.jpg"))
                {
                    if (s == null) return null;
                    using (var img = Image.FromStream(s))
                    {
                        int w = 512, h = 512;
                        var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.Clear(Color.Transparent);
                            var cm = new System.Drawing.Imaging.ColorMatrix(new float[][]
                            {
                                new float[]{1,0,0,0,0},
                                new float[]{0,1,0,0,0},
                                new float[]{0,0,1,0,0},
                                new float[]{0,0,0,0.34f,0},
                                new float[]{0,0,0,0,1}
                            });
                            var ia = new System.Drawing.Imaging.ImageAttributes();
                            ia.SetColorMatrix(cm);
                            g.DrawImage(img, new Rectangle(0, 0, w, h), 0, 0, img.Width, img.Height,
                                        GraphicsUnit.Pixel, ia);
                        }
                        return bmp;
                    }
                }
            }
            catch { return null; }
        }

        void BuildRoots()
        {
            _roots.Clear();
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable) continue;
                    _roots.Add(d.Name);
                }
            }
            catch { }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home) && !_roots.Contains(home)) _roots.Add(home);
            if (_roots.Count == 0) _roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            _root = PickDefaultRoot();
        }

        string PickDefaultRoot()
        {
            for (int i = 0; i < _roots.Count; i++)
                if (_roots[i].Length == 3 && _roots[i][0] == 'D') return _roots[i];
            return _roots[0];
        }

        void TryLoadCache()
        {
            var r = Cache.Load();
            if (r == null) return;
            _data = r;
            _root = r.Root;
            BuildLayers();
        }

        void LayoutAreas()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            _areaTl = new Rectangle(24, 74, (int)(w * 0.605) - 24, h - 74 - 46);
            _areaPnl = new Rectangle(_areaTl.Right + 18, 74, w - _areaTl.Right - 18 - 24, h - 74 - 46);
            _labelW = Math.Max(140, Math.Min(360, (int)(_areaTl.Width * 0.45)));
            if (_areaPnl.Width < 220) _areaPnl.Width = 220;
        }

        // ── 扫描控制 ─────────────────────────────────
        void ClearCache()
        {
            if (_scanning) return;
            Cache.Delete();
            _data = null;
            _layers.Clear();
            _top.Clear();
            _hgt.Clear();
            _selLayer = -1;
            _selFile = -1;
            _scrollY = 0;
            _fileScroll = 0;
            _contentH = 0;
            _bands.Clear();
            _pinActive = false;
            _shareDirty = true;
            InvalidateRockBg();
            Invalidate();
        }

        void StartScan(string root)
        {
            if (_scanning) return;
            _root = root;
            _scanning = true;
            _scanner = new Scanner(root);
            _scanThread = new Thread(new ThreadStart(delegate
            {
                ScanResult r = _scanner.Run();
                try { BeginInvoke(new Action(delegate { OnScanDone(r); })); }
                catch { }
            }));
            _scanThread.IsBackground = true;
            _scanThread.Start();
            _tick.Start();
            Invalidate();
        }

        void OnScanDone(ScanResult r)
        {
            _scanning = false;
            _tick.Stop();
            if (_scanner != null && _scanner.Cancelled)
            {
                Invalidate();
                return;
            }
            _scanner = null;
            if (r != null) _data = r;
            BuildLayers();
            if (_data != null) Cache.Save(_data);
            _scrollY = 0;
            _selLayer = -1;
            _fileScroll = 0;
            Invalidate();
        }

        void StartBigScan()
        {
            if (_scanning || _bigScanning) return;
            long mb;
            if (!long.TryParse(_bigThresh, out mb) || mb <= 0) { mb = 100; _bigThresh = "100"; }
            if (mb > 1024 * 1024) { mb = 1024 * 1024; _bigThresh = mb.ToString(); }
            long bytes = mb * 1024L * 1024L;

            _bigScanning = true;
            _bigMode = true;
            _bigFiles.Clear();
            _bigScroll = 0;
            _bigSel = -1;
            _bigRoot = _root;
            _bigTotalBytes = 0;
            _bigScanner = new Scanner(_root, bytes);
            var th = new Thread(new ThreadStart(delegate
            {
                ScanResult r = _bigScanner.Run();
                try { BeginInvoke(new Action(delegate { OnBigScanDone(r); })); }
                catch { }
            }));
            th.IsBackground = true;
            th.Start();
            _tick.Start();
            Invalidate();
        }

        void OnBigScanDone(ScanResult r)
        {
            _bigScanning = false;
            _tick.Stop();
            if (_bigScanner != null && _bigScanner.Cancelled)
            {
                Invalidate();
                return;
            }
            _bigScanner = null;
            if (r != null)
            {
                _bigFiles = r.BigFiles;
                _bigTotalBytes = 0;
                foreach (var it in _bigFiles) _bigTotalBytes += it.Size;
            }
            Invalidate();
        }

        void BuildLayers()
        {
            _layers.Clear();
            _shareDirty = true;
            _top.Clear();
            _hgt.Clear();
            if (_data == null) return;

            DateTime today = DateTime.Today;
            var map = new Dictionary<long, Layer>();

            foreach (var kv in _data.Days)
            {
                var b = kv.Value;
                if (b.Count == 0) continue;
                int y = b.Day / 10000, m = (b.Day / 100) % 100, d = b.Day % 100;
                DateTime day;
                try { day = new DateTime(y, m, d); } catch { continue; }
                if (day > today) day = today;
                int age = (today - day).Days;

                int gran; DateTime start; long key;
                if (age <= 90) { gran = 0; start = day.AddDays(-(((int)day.DayOfWeek + 6) % 7)); key = start.Ticks; }
                else if (age <= 1095) { gran = 1; start = new DateTime(day.Year, day.Month, 1); key = start.Ticks; }
                else { gran = 2; start = new DateTime(day.Year, 1, 1); key = start.Ticks; }

                Layer L;
                if (!map.TryGetValue(key, out L))
                {
                    L = new Layer();
                    L.Start = start;
                    L.Gran = gran;
                    L.End = gran == 0 ? start.AddDays(6) : (gran == 1 ? start.AddMonths(1).AddDays(-1) : start.AddYears(1).AddDays(-1));
                    if (L.End > today) L.End = today;
                    map[key] = L;
                }
                L.Count += b.Count;
                L.Bytes += b.Bytes;
                for (int i = 0; i < 10; i++) L.Types[i] += b.Types[i];
                L.Items.AddRange(b.Items);
            }

            var list = new List<Layer>(map.Values);
            list.Sort(delegate (Layer a, Layer b) { return b.Start.CompareTo(a.Start); });

            foreach (var L in list)
            {
                L.Items.Sort(delegate (FileItem a, FileItem b) { return b.Size.CompareTo(a.Size); });
                if (L.Items.Count > 400) L.Items.RemoveRange(400, L.Items.Count - 400);
                L.Label = MakeLabel(L);
                L.Sub = MakeSub(L);
                _layers.Add(L);
            }
            RecalcHeights();
            BuildBands();
        }

        string MakeLabel(Layer L)
        {
            if (L.Gran == 0) return L.Start.Month + "." + L.Start.Day + "–" + L.End.Month + "." + L.End.Day;
            if (L.Gran == 1) return L.Start.ToString("yyyy.MM");
            return L.Start.Year + " 年";
        }

        string MakeSub(Layer L)
        {
            if (L.Gran == 0) return L.Start.ToString("yyyy.MM.dd") + " — " + L.End.ToString("MM.dd");
            if (L.Gran == 1) return L.Start.ToString("yyyy 年 M 月");
            return L.Start.ToString("yyyy 年");
        }

        void RecalcHeights()
        {
            _top.Clear(); _hgt.Clear();
            int maxC = 1;
            foreach (var L in _layers) if (L.Count > maxC) maxC = L.Count;
            int y = 0;
            foreach (var L in _layers)
            {
                int hh = 18 + (int)(52 * Math.Sqrt(L.Count / (double)maxC));
                if (hh < 18) hh = 18;
                if (hh > 70) hh = 70;
                _top.Add(y);
                _hgt.Add(hh);
                y += hh + 4;
            }
            _contentH = y;
        }

        // ── 时间分段：连续岩石块 + 提示线 + 日期钉 ──────
        void BuildBands()
        {
            _bands.Clear();
            if (_data == null || _data.Days.Count == 0) { _contentH = 0; return; }
            DateTime now = DateTime.Today;
            DateTime oldest = now;
            int minDay = int.MaxValue;
            foreach (var kv in _data.Days)
                if (kv.Value.Count > 0 && kv.Key < minDay) minDay = kv.Key;
            if (minDay != int.MaxValue)
            {
                try { oldest = new DateTime(minDay / 10000, (minDay / 100) % 100, minDay % 100); }
                catch { oldest = now.AddDays(-1); }
            }
            if (oldest > now) oldest = now.AddDays(-1);
            if (oldest < now.AddDays(-11000)) oldest = now.AddDays(-11000);

            var edges = new List<DateTime>();
            edges.Add(now);
            var cuts = new List<DateTime>();
            cuts.Add(now.AddMonths(-1));
            cuts.Add(now.AddMonths(-3));
            cuts.Add(now.AddMonths(-6));
            cuts.Add(now.AddYears(-1));
            for (int y = 2; y <= 200; y++)
            {
                var c = now.AddYears(-y);
                if (c <= oldest) break;
                cuts.Add(c);
            }
            foreach (var c in cuts)
                if (c < now && c > oldest) edges.Add(c);
            if (oldest < edges[edges.Count - 1]) edges.Add(oldest);

            var uniq = new List<DateTime>();
            foreach (var e in edges)
                if (uniq.Count == 0 || uniq[uniq.Count - 1] > e) uniq.Add(e);
            edges = uniq;

            int[] heights = { 120, 90, 90, 110, 120 };
            for (int i = 0; i < edges.Count - 1; i++)
            {
                var b = new Band();
                b.Newest = edges[i];
                b.Oldest = edges[i + 1];
                b.Height = i < heights.Length ? heights[i] : 100;
                b.Label = BandLabel(i);
                _bands.Add(b);
            }

            int acc = 0;
            foreach (var b in _bands) { b.Top = acc; acc += b.Height; }
            _contentH = acc;

            foreach (var kv in _data.Days)
            {
                var db = kv.Value;
                if (db.Count == 0) continue;
                int yy = db.Day / 10000, mm = (db.Day / 100) % 100, dd = db.Day % 100;
                DateTime day;
                try { day = new DateTime(yy, mm, dd); } catch { continue; }
                if (day > now) day = now;
                foreach (var b in _bands)
                {
                    if (day >= b.Oldest && day <= b.Newest)
                    {
                        b.Count += db.Count;
                        for (int k = 0; k < 10; k++) b.Types[k] += db.Types[k];
                        break;
                    }
                }
            }

            // 裁掉尾部没有任何文件的空段（极端旧日期会造出一堆空年）
            while (_bands.Count > 1 && _bands[_bands.Count - 1].Count == 0)
                _bands.RemoveAt(_bands.Count - 1);
            _bands[_bands.Count - 1].Label = "更早";

            acc = 0;
            foreach (var b in _bands) { b.Top = acc; acc += b.Height; }
            _contentH = acc;
            InvalidateRockBg();
        }

        /// 数据或分段变了，烘焙好的岩层长图就作废，下次绘制重建
        void InvalidateRockBg()
        {
            if (_rockBg != null) { _rockBg.Dispose(); _rockBg = null; }
            _rockBgW = -1;
            _rockBgH = -1;
        }

        string BandLabel(int i)
        {
            switch (i)
            {
                case 0: return "近 1 个月";
                case 1: return "1–3 月";
                case 2: return "3–6 月";
                case 3: return "6–12 月";
            }
            int a = i - 3;
            return a + "–" + (a + 1) + " 年";
        }

        DateTime TimeAt(int screenY)
        {
            if (_bands.Count == 0) return DateTime.Today;
            int contentY = screenY - (_areaTl.Top + PlateH + 6 - _scrollY);
            foreach (var b in _bands)
            {
                if (contentY >= b.Top && contentY <= b.Top + b.Height)
                {
                    double t = (contentY - b.Top) / (double)b.Height;
                    if (t < 0) t = 0; if (t > 1) t = 1;
                    long span = b.Newest.Ticks - b.Oldest.Ticks;
                    return new DateTime(b.Newest.Ticks - (long)(span * t));
                }
            }
            if (contentY < 0) return _bands[0].Newest;
            return _bands[_bands.Count - 1].Oldest;
        }

        int ContentYOf(DateTime t)
        {
            foreach (var b in _bands)
            {
                if (t <= b.Newest && t >= b.Oldest)
                {
                    double span = (b.Newest - b.Oldest).TotalDays;
                    double fromNew = (b.Newest - t).TotalDays;
                    double frac = span <= 0 ? 0 : fromNew / span;
                    return b.Top + (int)(b.Height * frac);
                }
            }
            if (_bands.Count == 0) return 0;
            if (t > _bands[0].Newest) return 0;
            return _contentH - 1;
        }

        int FindLayerAt(DateTime t)
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                var L = _layers[i];
                if (t >= L.Start && t <= L.End) return i;
            }
            return _layers.Count > 0 ? _layers.Count - 1 : -1;
        }

        Rectangle RockRect()
        {
            int bx = _areaTl.Left + _labelW + 4;
            int bw = _areaTl.Width - _labelW - 4 - 14;
            int top = _areaTl.Top + PlateH;
            return new Rectangle(bx, top, bw, Math.Max(12, _areaTl.Bottom - top));
        }

        bool InRock(int mx, int my)
        {
            return RockRect().Contains(mx, my);
        }

        // 全盘按类型的体积汇总（饼图数据；数据或缓存变了才重算）
        void BuildTypeShare()
        {
            if (!_shareDirty) return;
            _shareDirty = false;
            _shareTotal = 0;
            for (int i = 0; i < 10; i++) _shareBytes[i] = 0;
            if (_data == null) return;
            foreach (var kv in _data.Days)
            {
                var b = kv.Value;
                for (int i = 0; i < 10; i++)
                {
                    _shareBytes[i] += b.TypeBytes[i];
                    _shareTotal += b.TypeBytes[i];
                }
            }
        }

        // 左栏常驻：当前盘的容量占比（每 20 秒最多重算一次）
        void RefreshDiskUsage()
        {
            if (DateTime.Now - _duAt < TimeSpan.FromSeconds(20)) return;
            _duAt = DateTime.Now;
            try
            {
                string r = System.IO.Path.GetPathRoot(_root);
                if (string.IsNullOrEmpty(r)) { _duRoot = ""; return; }
                var d = new DriveInfo(r);
                if (!d.IsReady) { _duRoot = ""; return; }
                _duRoot = d.Name.TrimEnd('\\');
                _duTotal = d.TotalSize;
                _duFree = d.TotalFreeSpace;
            }
            catch { _duRoot = ""; }
        }

        // 右栏列表：按当前排序方式与类型筛选重建（同一层同参数只算一次）
        void BuildPanel()
        {
            if (_selLayer < 0 || _selLayer >= _layers.Count)
            {
                _panel.Clear();
                _panelLayer = -1; _panelSort = _sortMode; _panelType = _typeFilter;
                return;
            }
            if (_panelLayer == _selLayer && _panelSort == _sortMode && _panelType == _typeFilter) return;
            _panelLayer = _selLayer; _panelSort = _sortMode; _panelType = _typeFilter;
            _panel.Clear();

            var src = _layers[_selLayer].Items;
            for (int i = 0; i < src.Count; i++)
                if (_typeFilter < 0 || src[i].Type == _typeFilter) _panel.Add(src[i]);

            if (_sortMode == 1)
                _panel.Sort(delegate (FileItem a, FileItem b) { return b.MTime.CompareTo(a.MTime); });
            else if (_sortMode == 2)
                _panel.Sort(delegate (FileItem a, FileItem b)
                {
                    int r = a.Type.CompareTo(b.Type);
                    return r != 0 ? r : b.Size.CompareTo(a.Size);
                });
            else
                _panel.Sort(delegate (FileItem a, FileItem b) { return b.Size.CompareTo(a.Size); });
            _fileScroll = 0;
        }

        // 落钉：把判定线放到鼠标所在的这一天
        void SetPin(int my)
        {
            if (_bands.Count == 0) return;
            int rockTop = _areaTl.Top + PlateH;
            if (my < rockTop) my = rockTop;
            if (my > _areaTl.Bottom) my = _areaTl.Bottom;
            DateTime t = TimeAt(my);
            int layer = FindLayerAt(t);
            _pinActive = true;
            _pinTime = t;
            if (layer != _selLayer)
            {
                _selLayer = layer;
                _fileScroll = 0;
                _selFile = -1;
            }
            Invalidate();
        }

        // ── 交互 ─────────────────────────────────────
        int HitLayer(int mx, int my)
        {
            if (!InRock(mx, my)) return -1;
            return FindLayerAt(TimeAt(my));
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            if (_drag && e.Button != MouseButtons.Left) _drag = false;
            if (_drag)
            {
                // 按住左键拖动 = 拖动日期判定线；拖到上下边缘时自动滚动
                int rockTop = _areaTl.Top + PlateH;
                if (e.Y < rockTop + 18) _scrollY = Math.Max(0, _scrollY - 12);
                else if (e.Y > _areaTl.Bottom - 18)
                {
                    int maxS = Math.Max(0, _contentH - (_areaTl.Height - PlateH - 12));
                    _scrollY = Math.Min(maxS, _scrollY + 12);
                }
                SetPin(e.Y);
                Cursor = Cursors.SizeNS;
                return;
            }
            Cursor = InRock(e.X, e.Y) ? Cursors.SizeNS : Cursors.Default;
        }

        void OnWheel(object sender, MouseEventArgs e)
        {
            if (_bigMode)
            {
                _bigScroll -= e.Delta > 0 ? 120 : -120;
                if (_bigScroll < 0) _bigScroll = 0;
                Invalidate();
                return;
            }
            if (_areaPnl.Contains(e.Location))
            {
                _fileScroll -= e.Delta > 0 ? 78 : -78;
                if (_fileScroll < 0) _fileScroll = 0;
                Invalidate();
                return;
            }
            _scrollY -= e.Delta > 0 ? 90 : -90;
            if (_scrollY < 0) _scrollY = 0;
            int maxS = Math.Max(0, _contentH - (_areaTl.Height - PlateH - 12));
            if (_scrollY > maxS) _scrollY = maxS;
            Invalidate();
        }

        void OnDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_bigDialog)
                {
                    if (_dlgOk.Contains(e.Location))
                    {
                        _bigDialog = false;
                        _editingBig = false;
                        if (!_scanning && !_bigScanning) _tick.Stop();
                        StartBigScan();
                    }
                    else if (_dlgCancel.Contains(e.Location) || !_dlgRect.Contains(e.Location))
                    {
                        _bigDialog = false;
                        _editingBig = false;
                        if (!_scanning && !_bigScanning) _tick.Stop();
                        Invalidate();
                    }
                    return;
                }
                if (_btn.Contains(e.Location))
                {
                    if (_scanning && _scanner != null) _scanner.Cancelled = true;
                    else if (_bigScanning && _bigScanner != null) _bigScanner.Cancelled = true;
                    else if (_bigMode) _bigMode = false;
                    else StartScan(_root);
                    Invalidate();
                    return;
                }
                for (int i = 0; i < _chips.Count; i++)
                {
                    if (_chips[i].Contains(e.Location))
                    {
                        if (!_scanning) { _bigMode = false; _root = _roots[i]; _data = null; _layers.Clear(); StartScan(_root); }
                        Invalidate();
                        return;
                    }
                }

                if (_bigMode)
                {
                    int bi = HitBigFile(e.Y);
                    if (bi >= 0)
                    {
                        _bigSel = bi;
                        _ctxItem = _bigFiles[bi];
                        Invalidate();
                    }
                    return;
                }

                if (_btnBig.Contains(e.Location))
                {
                    if (!_scanning)
                    {
                        _bigDialog = true;
                        _editingBig = true;
                        if (!_scanning && !_bigScanning) _tick.Start();
                        Invalidate();
                    }
                    return;
                }
                if (_btnClear.Contains(e.Location))
                {
                    ClearCache();
                    return;
                }

                if (InRock(e.X, e.Y))
                {
                    // 按住就落钉，拖动时判定线跟着鼠标走
                    _drag = true;
                    SetPin(e.Y);
                    return;
                }
                if (_areaPnl.Contains(e.Location) && _selLayer >= 0)
                {
                    for (int i = 0; i < _sortRects.Count; i++)
                        if (_sortRects[i].Contains(e.Location))
                        {
                            _sortMode = i;
                            Invalidate();
                            return;
                        }
                    for (int i = 0; i < _legendRects.Count; i++)
                        if (_legendRects[i].Contains(e.Location))
                        {
                            int k = _legendKeys[i];
                            _typeFilter = (_typeFilter == k) ? -1 : k;
                            Invalidate();
                            return;
                        }
                    int idx = RowAt(e.Y);
                    if (idx >= 0)
                    {
                        _selFile = idx;
                        _ctxItem = _panel[idx];
                        Invalidate();
                    }
                }
            }
        }

        int RowAt(int my)
        {
            if (_selLayer < 0 || _selLayer >= _layers.Count) return -1;
            int rowH = RowH;
            int listTop = _rowYBase;
            if (_rowY.Count == 0) return -1;
            int idx = (my - listTop + _fileScroll) / rowH;
            if (idx < 0 || idx >= _panel.Count) return -1;
            int rowY = listTop + idx * rowH - _fileScroll;
            if (my < rowY || my > rowY + rowH) return -1;
            return idx;
        }

        int HitBigFile(int my)
        {
            int listTop = 74 + 32;
            int listBottom = ClientSize.Height - 46;
            int rowH = 40;
            if (my < listTop || my > listBottom) return -1;
            int idx = (my - listTop + _bigScroll) / rowH;
            if (idx < 0 || idx >= _bigFiles.Count) return -1;
            int ry = listTop + idx * rowH - _bigScroll;
            if (my < ry || my > ry + rowH) return -1;
            return idx;
        }

        void OnDouble(object sender, MouseEventArgs e)
        {
            if (_bigMode)
            {
                int bi = HitBigFile(e.Y);
                if (bi >= 0) OpenFile(_bigFiles[bi]);
                return;
            }
            if (_selLayer < 0 || _selLayer >= _layers.Count) return;
            int idx = RowAt(e.Y);
            if (idx >= 0) OpenFile(_panel[idx]);
        }

        void OnMouseUp(object sender, MouseEventArgs e) { }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _drag)
            {
                _drag = false;
                Cursor = InRock(e.X, e.Y) ? Cursors.SizeNS : Cursors.Default;
                base.OnMouseUp(e);
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                if (_bigMode)
                {
                    int bi = HitBigFile(e.Y);
                    if (bi >= 0)
                    {
                        _ctxItem = _bigFiles[bi];
                        _ctx.Show(this, e.Location);
                    }
                }
                else if (_selLayer >= 0 && _selLayer < _layers.Count && _areaPnl.Contains(e.Location))
                {
                    int idx = RowAt(e.Y);
                    if (idx >= 0)
                    {
                        _ctxItem = _panel[idx];
                        _ctx.Show(this, e.Location);
                    }
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (_editingBig)
            {
                if (char.IsDigit(e.KeyChar) && _bigThresh.Length < 7)
                {
                    _bigThresh += e.KeyChar;
                    Invalidate();
                }
                e.Handled = true;
            }
            base.OnKeyPress(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_editingBig)
            {
                if (e.KeyCode == Keys.Back)
                {
                    if (_bigThresh.Length > 0) _bigThresh = _bigThresh.Substring(0, _bigThresh.Length - 1);
                    Invalidate();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    _editingBig = false;
                    _bigDialog = false;
                    if (!_scanning && !_bigScanning) _tick.Stop();
                    StartBigScan();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    _editingBig = false;
                    _bigDialog = false;
                    if (!_scanning && !_bigScanning) _tick.Stop();
                    Invalidate();
                    e.Handled = true;
                }
            }
            base.OnKeyDown(e);
        }
    }
}
