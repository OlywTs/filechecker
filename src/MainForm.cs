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
        Rectangle _areaTl;
        Rectangle _areaPnl;
        int _scrollY;
        int _fileScroll;
        int _hoverLayer = -1;
        int _selLayer = -1;
        int _selFile = -1;
        int _contentH;
        int _mx = -1, _my = -1;
        List<int> _top = new List<int>();
        List<int> _hgt = new List<int>();
        List<int> _rowY = new List<int>();
        Bitmap _noise;
        Font _fTitle, _fHead, _fBody, _fSmall, _fMono, _fNum;
        System.Windows.Forms.Timer _tick;
        ContextMenuStrip _ctx;
        FileItem _ctxItem;
        int _dots;
        int _rowYBase;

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

            _fTitle = new Font("Georgia", 15f, FontStyle.Regular);
            _fHead = new Font("Microsoft YaHei", 11.5f, FontStyle.Bold);
            _fBody = new Font("Microsoft YaHei", 9f, FontStyle.Regular);
            _fSmall = new Font("Microsoft YaHei", 8f, FontStyle.Regular);
            _fMono = new Font("Consolas", 8.5f, FontStyle.Regular);
            _fNum = new Font("Consolas", 9f, FontStyle.Regular);

            _noise = MakeNoise();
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
            MouseLeave += delegate
            {
                _mx = -1; _my = -1; _hoverLayer = -1;
                Invalidate();
            };
            Resize += delegate { LayoutAreas(); Invalidate(); };
            FormClosing += delegate
            {
                if (_scanner != null) _scanner.Cancelled = true;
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
            _hoverLayer = -1;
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

        void BuildLayers()
        {
            _layers.Clear();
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

        // ── 交互 ─────────────────────────────────────
        int HitLayer(int mx, int my)
        {
            if (mx < _areaTl.Left || mx > _areaTl.Right) return -1;
            if (my < _areaTl.Top || my > _areaTl.Bottom) return -1;
            int y = _areaTl.Top + 6 - _scrollY;
            for (int i = 0; i < _layers.Count; i++)
            {
                int top = y + _top[i];
                if (my >= top && my <= top + _hgt[i]) return i;
            }
            return -1;
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            _mx = e.X; _my = e.Y;
            _hoverLayer = HitLayer(e.X, e.Y);
            Invalidate();
        }

        void OnWheel(object sender, MouseEventArgs e)
        {
            if (_areaPnl.Contains(e.Location))
            {
                _fileScroll -= e.Delta > 0 ? 78 : -78;
                if (_fileScroll < 0) _fileScroll = 0;
                Invalidate();
                return;
            }
            _scrollY -= e.Delta > 0 ? 90 : -90;
            if (_scrollY < 0) _scrollY = 0;
            int maxS = Math.Max(0, _contentH - (_areaTl.Height - 12));
            if (_scrollY > maxS) _scrollY = maxS;
            Invalidate();
        }

        void OnDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_btn.Contains(e.Location))
                {
                    if (_scanning && _scanner != null) _scanner.Cancelled = true;
                    else StartScan(_root);
                    Invalidate();
                    return;
                }
                if (_btnClear.Contains(e.Location))
                {
                    ClearCache();
                    return;
                }
                for (int i = 0; i < _chips.Count; i++)
                {
                    if (_chips[i].Contains(e.Location))
                    {
                        if (!_scanning) { _root = _roots[i]; _data = null; _layers.Clear(); StartScan(_root); }
                        Invalidate();
                        return;
                    }
                }

                int hit = HitLayer(e.X, e.Y);
                if (hit >= 0)
                {
                    _selLayer = hit;
                    _fileScroll = 0;
                    _selFile = -1;
                    Invalidate();
                    return;
                }
                if (_areaPnl.Contains(e.Location) && _selLayer >= 0)
                {
                    int idx = RowAt(e.Y);
                    if (idx >= 0)
                    {
                        _selFile = idx;
                        _ctxItem = _layers[_selLayer].Items[idx];
                        Invalidate();
                    }
                }
            }
        }

        int RowAt(int my)
        {
            if (_selLayer < 0 || _selLayer >= _layers.Count) return -1;
            int rowH = 26;
            int listTop = _rowYBase;
            if (_rowY.Count == 0) return -1;
            int idx = (my - listTop + _fileScroll) / rowH;
            if (idx < 0 || idx >= _layers[_selLayer].Items.Count) return -1;
            int rowY = listTop + idx * rowH - _fileScroll;
            if (my < rowY || my > rowY + rowH) return -1;
            return idx;
        }

        void OnDouble(object sender, MouseEventArgs e)
        {
            if (_selLayer < 0 || _selLayer >= _layers.Count) return;
            int idx = RowAt(e.Y);
            if (idx >= 0) OpenFile(_layers[_selLayer].Items[idx]);
        }

        void OnMouseUp(object sender, MouseEventArgs e) { }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                if (_selLayer >= 0 && _selLayer < _layers.Count && _areaPnl.Contains(e.Location))
                {
                    int idx = RowAt(e.Y);
                    if (idx >= 0)
                    {
                        _ctxItem = _layers[_selLayer].Items[idx];
                        _ctx.Show(this, e.Location);
                    }
                }
            }
            base.OnMouseUp(e);
        }
    }
}
