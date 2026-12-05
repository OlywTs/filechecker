using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace FileArchaeologist
{
    // ── 主窗口：绘制 + 工具 ──────────────────────────
    public partial class MainForm : Form
    {
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rc = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            EnsurePaper(rc.Width, rc.Height);
            if (_paperBg != null) g.DrawImageUnscaled(_paperBg, 0, 0);
            else
            {
                using (var bg = new LinearGradientBrush(rc, P.Paper1, P.Paper2, 90f))
                    g.FillRectangle(bg, rc);
                using (var tb = new TextureBrush(_noise))
                    g.FillRectangle(tb, rc);
            }

            DrawToolbar(g);
            if (_bigMode)
            {
                DrawBigFiles(g);
            }
            else
            {
                DrawTimeline(g);
                DrawPanel(g);
            }
            DrawStatus(g);
            if (_bigDialog) DrawBigDialog(g);
        }

        // ── 文字：GDI+ DrawString 版（TextRenderer 每调用一次约 0.45ms，一屏 60 次就 27ms，
        //    同样的排版用 DrawString 只要 1.6ms，肉眼观感基本一致）
        static readonly StringFormat _sfL = new StringFormat();
        static readonly StringFormat _sfC = new StringFormat();
        static readonly StringFormat _sfR = new StringFormat();
        static readonly SolidBrush _brText = new SolidBrush(Color.Black);

        static StringFormat SF(TextFormatFlags fl)
        {
            bool center = (fl & TextFormatFlags.HorizontalCenter) != 0;
            bool right = (fl & TextFormatFlags.Right) != 0;
            var sf = center ? _sfC : (right ? _sfR : _sfL);
            sf.Alignment = center ? StringAlignment.Center : (right ? StringAlignment.Far : StringAlignment.Near);
            sf.LineAlignment = (fl & TextFormatFlags.VerticalCenter) != 0 ? StringAlignment.Center : StringAlignment.Near;
            sf.Trimming = (fl & TextFormatFlags.EndEllipsis) != 0 ? StringTrimming.EllipsisCharacter : StringTrimming.None;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            sf.HotkeyPrefix = System.Drawing.Text.HotkeyPrefix.None;
            return sf;
        }

        static void Txt(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags fl)
        {
            _brText.Color = c;
            g.DrawString(s, f, _brText, r, SF(fl));
        }

        static void Txt(Graphics g, string s, Font f, Point pt, Color c, TextFormatFlags fl)
        {
            _brText.Color = c;
            g.DrawString(s, f, _brText, pt, SF(fl));
        }

        static Size MeasureTxt(Graphics g, string s, Font f)
        {
            var sz = g.MeasureString(s, f, 4000, StringFormat.GenericTypographic);
            return new Size((int)Math.Ceiling(sz.Width) + 4, (int)Math.Ceiling(sz.Height));
        }

        /// 纸面底图（渐变+噪点）只烘焙一次，之后每帧一次整图贴，省掉 40ms 级的矢量填充
        void EnsurePaper(int w, int h)
        {
            if (_paperBg != null && _paperW == w && _paperH == h) return;
            if (_paperBg != null) { _paperBg.Dispose(); _paperBg = null; }
            _paperW = w; _paperH = h;
            if (w <= 0 || h <= 0) return;
            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                var rc = new Rectangle(0, 0, w, h);
                using (var bg = new LinearGradientBrush(rc, P.Paper1, P.Paper2, 90f))
                    g.FillRectangle(bg, rc);
                using (var tb = new TextureBrush(_noise))
                    g.FillRectangle(tb, rc);
            }
            _paperBg = bmp;
        }

        void DrawToolbar(Graphics g)
        {
            _chips.Clear();
            int x = 24, y = 18;
            // 盘符按钮排到右侧按钮区前就停，避免叠到按钮上
            int limit;
            if (_bigMode) limit = ClientSize.Width - 152 - 16;
            else if (_data != null && !_scanning) limit = ClientSize.Width - 432 - 16;
            else limit = ClientSize.Width - 244 - 16;

            foreach (var r in _roots)
            {
                string t = r;
                Size sz = MeasureTxt(g, t, _fBody);
                int w = sz.Width + 28;
                if (x + w > limit) break;
                var rect = new Rectangle(x, y, w, 30);
                _chips.Add(rect);
                bool sel = (r == _root);
                using (var path = RoundRect(rect, 15))
                {
                    if (sel)
                    {
                        using (var br = new SolidBrush(P.Accent)) g.FillPath(br, path);
                        Txt(g, t, _fBody, rect, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                        using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
                        Txt(g, t, _fBody, rect, P.InkSoft,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
                x += w + 8;
            }

            // 找大文件按钮（大文件视图下隐藏）
            if (!_bigMode)
            {
                _btnBig = new Rectangle(ClientSize.Width - 244, y, 88, 30);
                using (var path = RoundRect(_btnBig, 5))
                {
                    using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                    using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
                    Txt(g, "找大文件", _fBody, _btnBig, P.InkSoft,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                // 清除缓存按钮（有缓存且非扫描时显示）
                if (_data != null && !_scanning)
                {
                    _btnClear = new Rectangle(ClientSize.Width - 432, y, 104, 30);
                    using (var path = RoundRect(_btnClear, 5))
                    {
                        using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                        using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
                        Txt(g, "清除缓存", _fBody, _btnClear, P.InkSoft,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
                else
                {
                    _btnClear = Rectangle.Empty;
                }
            }
            else
            {
                _btnBig = Rectangle.Empty;
                _btnClear = Rectangle.Empty;
            }

            _btn = new Rectangle(ClientSize.Width - 152, y, 128, 30);
            using (var path = RoundRect(_btn, 5))
            {
                using (var br = new SolidBrush(_scanning || _bigScanning ? Color.FromArgb(120, 110, 92) : P.Accent))
                    g.FillPath(br, path);
                string txt = (_scanning || _bigScanning) ? "取消扫描" : (_bigMode ? "返回考古" : (_data == null ? "开始挖掘" : "重新扫描"));
                Txt(g, txt, _fBody, _btn, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            using (var pn = new Pen(P.Line))
                g.DrawLine(pn, 24, 62, ClientSize.Width - 24, 62);
        }

        void DrawTimeline(Graphics g)
        {
            var area = _areaTl;
            var rock = new Rectangle(area.Left, area.Top + PlateH, area.Width,
                                     Math.Max(20, area.Height - PlateH));
            int scroll = _scrollY;
            int maxScroll = Math.Max(0, _contentH - (rock.Height - 12));
            if (scroll > maxScroll) scroll = maxScroll;
            if (scroll < 0) scroll = 0;
            _scrollY = scroll;

            int bandX = area.Left + _labelW + 4;
            int bandW = area.Width - _labelW - 4 - 14;
            int bandRight = bandX + bandW;
            int typeW = 16;
            int rockW = bandW - typeW - 4;

            if (_scanning && _data == null)
            {
                Txt(g, "正在往下挖……", _fHead,
                    new Rectangle(area.Left, area.Top + 120, area.Width, 30), P.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                DrawDiskPlate(g, area);
                return;
            }
            if (_layers.Count == 0 || _bands.Count == 0)
            {
                Txt(g, "选一个盘，按下「开始挖掘」。", _fHead,
                    new Rectangle(area.Left, area.Top + 100, area.Width, 30), P.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                Txt(g, "第一次要扫几分钟，之后会缓存。", _fBody,
                    new Rectangle(area.Left, area.Top + 132, area.Width, 26), P.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                DrawDiskPlate(g, area);
                return;
            }

            int y = rock.Top + 6 - scroll;

            // 1. 整块岩石：渐变+材质+层理+化石全部预烘焙成一张长图，滚动时只做一次贴图
            var oldClip = g.Clip;
            g.SetClip(rock);
            BuildRockBg(rockW, _contentH);
            if (_rockBg != null && _contentH > 0)
                g.DrawImage(_rockBg, new Rectangle(bandX, y, rockW, _rockBg.Height));

            // 2. 类型比例条（每帧只画右边缘这一条，很轻）
            int acc = 0;
            for (int di = 0; di < _bands.Count; di++)
            {
                var b = _bands[di];
                int top = y + acc;
                int hh = b.Height;
                acc += hh;
                if (top + hh < rock.Top) continue;
                if (top > rock.Bottom) break;
                if (b.Count <= 0) continue;

                int tbx = bandRight - typeW;
                double acc2 = 0;
                for (int k = 0; k < 10; k++)
                {
                    if (b.Types[k] == 0) continue;
                    int sh = (int)Math.Round(hh * (b.Types[k] / (double)b.Count));
                    if (sh < 1) sh = 1;
                    int yy = top + (int)Math.Round(acc2);
                    int hh2 = Math.Min(sh, top + hh - yy);
                    if (hh2 > 0)
                        using (var br = new SolidBrush(Types.Colors[k]))
                            g.FillRectangle(br, new Rectangle(tbx, yy, typeW, hh2));
                    acc2 += b.Types[k] / (double)b.Count;
                }
            }
            g.Clip = oldClip;

            // 3. 左侧时间标签（手工过滤，避免溢出到工具栏/状态栏）
            acc = 0;
            foreach (var b in _bands)
            {
                int top = y + acc;
                acc += b.Height;
                if (top + b.Height < rock.Top - 12) continue;
                if (top > rock.Bottom) break;
                Txt(g, b.Label, _fSmall,
                    new Rectangle(area.Left, top + 4, _labelW, 18), P.InkSoft,
                    TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            // 4. 点击钉：点的位置对应日期，移开不消失
            if (_pinActive)
            {
                int py = y + ContentYOf(_pinTime);
                if (py >= rock.Top - 4 && py <= rock.Bottom + 4)
                {
                    using (var pn = new Pen(P.Accent, 1.5f))
                        g.DrawLine(pn, bandX - 8, py, bandRight + 2, py);
                    string ds = _pinTime.ToString("yyyy.MM.dd");
                    var sz = MeasureTxt(g, ds, _fSmall);
                    int lx = bandX + 8;
                    int ly = py - 22;
                    if (ly < rock.Top + 2) ly = py + 6;
                    var lr = new Rectangle(lx, ly, sz.Width + 14, 18);
                    using (var br = new SolidBrush(P.Panel))
                        g.FillRectangle(br, lr);
                    using (var pn = new Pen(P.Accent, 1f))
                        g.DrawRectangle(pn, lr);
                    Txt(g, ds, _fSmall, lr, P.Accent,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
            }

            // 5. 时间轴竖线
            using (var pn = new Pen(Color.FromArgb(70, 160, 140, 100)))
                g.DrawLine(pn, area.Left + _labelW - 4, rock.Top + 6, area.Left + _labelW - 4,
                    Math.Min(rock.Bottom, y + _contentH));

            // 6. 左上角常驻：当前盘容量占比
            DrawDiskPlate(g, area);
        }

        // 左栏常驻小牌：这个盘用了多少 / 一共多少
        // 左栏正中：整个盘里各类文件按体积的占比（尺寸随窗口缩放：面板宽取自左栏宽，饼图直径取自面板宽）
        void DrawDiskPlate(Graphics g, Rectangle area)
        {
            BuildTypeShare();

            int pw = Math.Max(112, _labelW - 76);          // 面板宽：给右侧年份标签留 ≈76px
            int d = pw - 68;                               // 甜甜圈直径
            int ph = d + 138;                              // 标题 + 饼图 + 六行图例
            int room = area.Height - 24;
            if (ph > room)
            {
                ph = Math.Max(150, room);
                d = Math.Max(64, ph - 138);
            }
            int py = area.Top + Math.Max(6, (area.Height - ph) / 2);
            var plate = new Rectangle(area.Left + 8, py, pw, ph);

            using (var path = RoundRect(plate, 8))
            {
                using (var br = new SolidBrush(Color.FromArgb(250, 250, 245, 232)))
                    g.FillPath(br, path);
                using (var pn = new Pen(Color.FromArgb(212, 197, 166)))
                    g.DrawPath(pn, path);
            }

            var oldClip = g.Clip;
            g.SetClip(plate);

            Txt(g, "类型占比", _fSmall, new Point(plate.Left + 14, plate.Top + 10), P.Accent,
                TextFormatFlags.NoPrefix);
            if (plate.Width >= 170)
            {
                Txt(g, _shareTotal > 0 ? FmtSize(_shareTotal) : "—", _fSmall,
                    new Rectangle(plate.Right - 86, plate.Top + 10, 72, 14), P.InkFaint,
                    TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            if (_shareTotal <= 0)
            {
                Txt(g, "扫描后显示占比", _fSmall,
                    new Rectangle(plate.Left + 14, plate.Top + 30 + d / 2 - 8, plate.Width - 28, 18), P.InkFaint,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                g.Clip = oldClip;
                return;
            }

            // 甜甜圈
            int pieX = plate.Left + (plate.Width - d) / 2;
            var pie = new Rectangle(pieX, plate.Top + 30, d, d);
            double a0 = -90.0;
            for (int k = 0; k < 10; k++)
            {
                if (_shareBytes[k] <= 0) continue;
                double sweep = 360.0 * _shareBytes[k] / (double)_shareTotal;
                using (var br = new SolidBrush(Types.Colors[k]))
                    g.FillPie(br, pie, (float)a0, (float)sweep);
                a0 += sweep;
            }
            int hi = Math.Max(14, (int)(d * 0.27));
            var hole = new Rectangle(pie.Left + hi, pie.Top + hi, d - hi * 2, d - hi * 2);
            using (var br = new SolidBrush(Color.FromArgb(250, 250, 245, 232)))
                g.FillEllipse(br, hole);
            using (var pn = new Pen(Color.FromArgb(140, 120, 96, 60)))
            {
                g.DrawEllipse(pn, pie);
                g.DrawEllipse(pn, hole);
            }

            // 图例：最大的 5 类 + 其余
            int lx = plate.Left + 14;
            int ly = plate.Top + 30 + d + 14;
            int lw = plate.Width - 28;
            int shown = 0;
            long rest = 0;
            var used = new bool[10];
            for (int pass = 0; pass < 10; pass++)
            {
                int best = -1;
                long bestV = -1;
                for (int k = 0; k < 10; k++)
                {
                    if (!used[k] && _shareBytes[k] > bestV) { bestV = _shareBytes[k]; best = k; }
                }
                if (best < 0 || bestV <= 0) break;
                used[best] = true;
                if (shown < 5)
                {
                    using (var br = new SolidBrush(Types.Colors[best]))
                        g.FillRectangle(br, lx, ly + 4, 7, 7);
                    Txt(g, Types.Names[best], _fSmall, new Rectangle(lx + 11, ly, lw - 11 - 40, 14), P.InkSoft,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    Txt(g, (_shareBytes[best] * 100.0 / _shareTotal).ToString("0.0") + "%", _fSmall,
                        new Rectangle(lx + lw - 40, ly, 40, 14), P.InkSoft,
                        TextFormatFlags.Right | TextFormatFlags.NoPrefix);
                    ly += 14;
                    shown++;
                }
                else
                {
                    rest += _shareBytes[best];
                }
            }
            if (rest > 0 && ly + 14 <= plate.Bottom - 8)
            {
                using (var br = new SolidBrush(Color.FromArgb(190, 150, 144, 136)))
                    g.FillRectangle(br, lx, ly + 4, 7, 7);
                Txt(g, "其余", _fSmall, new Rectangle(lx + 11, ly, lw - 11 - 40, 14), P.InkFaint,
                    TextFormatFlags.NoPrefix);
                Txt(g, (rest * 100.0 / _shareTotal).ToString("0.0") + "%", _fSmall,
                    new Rectangle(lx + lw - 40, ly, 40, 14), P.InkFaint,
                    TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            g.Clip = oldClip;
        }
        int MaxCount()
        {
            int m = 1;
            foreach (var L in _layers) if (L.Count > m) m = L.Count;
            return m;
        }

        // ── 岩石背景烘焙 ───────────────────────────────────────────────
        /// 渐变 + 岩石材质 + 层理 + 化石 + 段界线，一次性画进一张长图。
        /// 之后每帧只是 DrawImage 一次，拖动日期线时才不会卡。
        void BuildRockBg(int w, int h)
        {
            if (_rockBg != null && _rockBgW == w && _rockBgH == h) return;
            if (_rockBg != null) { _rockBg.Dispose(); _rockBg = null; }
            _rockBgW = w; _rockBgH = h;
            if (w <= 8 || h <= 0) return;

            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                // 竖直渐变：从近纸色一路走到深褐，越往下越古老。
                // 用多色标让前 1/4 就明显变深，否则一屏只看得到 20% 的渐变，像一块纯色。
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                           P.LayerNew, P.LayerOld, LinearGradientMode.Vertical))
                {
                    brush.InterpolationColors = new ColorBlend
                    {
                        Colors = new Color[]
                        {
                            Color.FromArgb(250, 245, 231),
                            Color.FromArgb(236, 227, 207),
                            Color.FromArgb(214, 196, 164),
                            Color.FromArgb(182, 154, 116),
                            Color.FromArgb(150, 118, 82),
                            Color.FromArgb(112, 80, 52),
                            Color.FromArgb(74, 46, 30)
                        },
                        Positions = new float[] { 0f, 0.10f, 0.22f, 0.38f, 0.55f, 0.75f, 1f }
                    };
                    g.FillRectangle(brush, new Rectangle(0, 0, w, h));
                }

                // 岩石材质（镜像平铺，接缝自动吻合）；透明度压得低，只贡献颗粒不抢明暗
                if (_strata != null)
                    using (var tb = new TextureBrush(_strata, WrapMode.TileFlipXY))
                        g.FillRectangle(tb, new Rectangle(0, 0, w, h));

                // 每段的层理、化石、碎石，以及段与段之间的界线
                int acc = 0;
                for (int i = 0; i < _bands.Count && acc < h; i++)
                {
                    var b = _bands[i];
                    int hh = Math.Min(b.Height, h - acc);
                    if (hh <= 0) break;
                    BandTint(g, i, acc, hh, w);          // 每段一种岩性色调
                    DrawStrataDetails(g, i, acc, hh, 0, w - 4);
                    if (acc > 0) DrawBandEdge(g, acc, w);
                    acc += b.Height;
                }

                // 两侧压暗，整块看起来像一段岩芯
                DrawRockVignette(g, w, h);
            }
            _rockBg = bmp;
        }

        /// 每段岩层给一层很淡的岩性色调：砂岩偏金、页岩偏青、泥岩偏红棕、灰岩偏浅、板岩偏深。
        void BandTint(Graphics g, int idx, int top, int hh, int w)
        {
            uint hv = (uint)(idx * 2654435761u) + 0x9E3779B9u;
            hv = hv * 1103515245u + 12345u;
            Color c;
            switch ((int)((hv >> 7) % 5))
            {
                case 0: c = Color.FromArgb(13, 236, 194, 104); break;
                case 1: c = Color.FromArgb(11, 104, 134, 118); break;
                case 2: c = Color.FromArgb(14, 198, 112, 64); break;
                case 3: c = Color.FromArgb(15, 255, 246, 214); break;
                default: c = Color.FromArgb(15, 42, 50, 66); break;
            }
            using (var br = new SolidBrush(c))
                g.FillRectangle(br, 0, top, w, hh);
        }

        /// 段与段之间：上方一点阴影、一条暗线、一条高光，做出岩层被叠起来的厚度感
        void DrawBandEdge(Graphics g, int y, int w)
        {
            using (var sh = new LinearGradientBrush(new Rectangle(0, y, w, 14),
                       Color.FromArgb(76, 26, 16, 8), Color.FromArgb(0, 26, 16, 8),
                       LinearGradientMode.Vertical))
                g.FillRectangle(sh, 0, y, w, 14);
            using (var pn = new Pen(Color.FromArgb(120, 40, 26, 14), 1f))
                g.DrawLine(pn, 0, y, w, y);
            using (var pn = new Pen(Color.FromArgb(74, 255, 246, 222), 1f))
                g.DrawLine(pn, 0, y + 1, w, y + 1);
        }

        /// 左右两侧压暗，让整块岩层看起来像一段圆柱形的岩芯
        void DrawRockVignette(Graphics g, int w, int h)
        {
            // 用逐列实心矩形做渐变：GDI+ 的 LinearGradientBrush 在边界会留一条 1px 硬线
            int ew = Math.Min(40, Math.Max(12, w / 7));
            for (int i = 0; i < ew; i += 2)
            {
                double t = 1.0 - i / (double)ew;
                int a = (int)Math.Round(92 * t * t);
                if (a <= 0) continue;
                using (var br = new SolidBrush(Color.FromArgb(a, 30, 18, 10)))
                {
                    g.FillRectangle(br, i, 0, 2, h);
                    g.FillRectangle(br, w - i - 2, 0, 2, h);
                }
            }
        }

        // ── 岩石感：沉积层理 + 化石印痕 ────────────────────────────────
        /// 每条时段岩层里画几道起伏的沉积线，再随机塞 0~2 枚化石。
        /// 随机数由层序号决定，所以滚动时图案稳定、不会闪。
        void DrawStrataDetails(Graphics g, int idx, int top, int hh, int left, int right)
        {
            if (right - left < 80 || hh < 26) return;
            uint hv = (uint)(idx * 2654435761u) + 0x9E3779B9u;
            int x0 = left + 6;
            int x1 = right - 6;
            int step = 11 + (int)((hv >> 20) % 6);

            // 先铺几道宽窄不一的深/浅沉积带，岩石的「层」感主要来自这个
            int bandY = top + 4;
            while (bandY < top + hh - 6)
            {
                hv = hv * 1103515245u + 12345u;
                int bh = 14 + (int)((hv >> 18) % 26);
                bool light = ((hv >> 26) & 1) == 0;
                int ba = 8 + (int)((hv >> 22) % 10);
                var rc2 = new Rectangle(x0, bandY, x1 - x0, Math.Min(bh, top + hh - 4 - bandY));
                if (rc2.Height > 0)
                    using (var br = new SolidBrush(light ? Color.FromArgb(ba, 255, 242, 208)
                                                         : Color.FromArgb(ba, 58, 38, 24)))
                        g.FillRectangle(br, rc2);
                bandY += bh + 3;
            }

            for (int yy = top + 8; yy < top + hh - 4; yy += step)
            {
                hv = hv * 1664525u + 1013904223u;
                bool dark = ((hv >> 15) & 1) == 0;
                int a = 12 + (int)((hv >> 24) % 14);
                int skew = (int)((hv >> 8) % 3) - 1;
                using (var p = new Pen(dark ? Color.FromArgb(a, 58, 38, 24) : Color.FromArgb(a, 255, 248, 224), 1f))
                    g.DrawLine(p, x0, yy, x1, yy + skew);
                // 硬层：偶尔一道更实的暗线
                if (((hv >> 27) & 7) == 0)
                    using (var p = new Pen(Color.FromArgb(30, 48, 32, 20), 2f))
                        g.DrawLine(p, x0, yy + 2, x1, yy + 2);
            }

            int nf = (int)((hv >> 11) % 3);
            for (int k = 0; k < nf; k++)
            {
                hv = hv * 22695477u + 1u;
                int span = Math.Max(30, x1 - x0 - 60);
                int fx = x0 + 26 + (int)((hv >> 7) % (uint)span);
                int fy = top + 14 + (int)((hv >> 17) % (uint)Math.Max(8, hh - 28));
                int r = 8 + (int)((hv >> 23) % 10);
                bool darkFossil = ((hv >> 10) & 1) == 0;
                var c = darkFossil
                    ? Color.FromArgb(52 + (int)((hv >> 9) % 22), 46, 30, 18)
                    : Color.FromArgb(56 + (int)((hv >> 9) % 28), 255, 252, 238);
                switch ((int)((hv >> 5) % 3))
                {
                    case 0: DrawAmmonite(g, fx, fy, r, c); break;
                    case 1: DrawShell(g, fx, fy, r, (hv % 314) * 0.01f, c); break;
                    default: DrawTrilobite(g, fx, fy, r, c); break;
                }
            }

            // 小碎石：几粒深浅不一的小石子
            int pebbles = 2 + (int)((hv >> 13) % 4);
            for (int k = 0; k < pebbles; k++)
            {
                hv = hv * 1103515245u + 12345u;
                int px = x0 + 8 + (int)((hv >> 6) % (uint)Math.Max(20, x1 - x0 - 16));
                int py = top + 6 + (int)((hv >> 14) % (uint)Math.Max(10, hh - 12));
                int pw = 3 + (int)((hv >> 20) % 5);
                int ph = 2 + (int)((hv >> 24) % 3);
                using (var br = new SolidBrush(Color.FromArgb(34, 66, 46, 30)))
                    g.FillEllipse(br, px, py, pw, ph);
                using (var br = new SolidBrush(Color.FromArgb(40, 255, 240, 210)))
                    g.FillEllipse(br, px, py - 1, pw - 1, 1);
            }
        }

        /// 菊石：对数螺旋 + 隔膜纹
        static void DrawAmmonite(Graphics g, float cx, float cy, float r, Color c)
        {
            var pts = new PointF[72];
            int n = 0;
            for (float th = 0; th < 4.3f * (float)Math.PI && n < pts.Length; th += 0.2f)
            {
                float rr = r * (float)Math.Exp(-0.17f * th);
                pts[n++] = new PointF(cx + rr * (float)Math.Cos(th), cy + rr * (float)Math.Sin(th));
            }
            if (n < 4) return;
            var arr = new PointF[n];
            Array.Copy(pts, arr, n);
            using (var p = new Pen(c, 1.1f))
            {
                g.DrawLines(p, arr);
                for (int i = 4; i < n - 2; i += 5)
                {
                    float th = i * 0.2f;
                    float rr1 = r * (float)Math.Exp(-0.17f * th);
                    float rr2 = rr1 * 1.3f;
                    g.DrawLine(p,
                        cx + rr1 * (float)Math.Cos(th), cy + rr1 * (float)Math.Sin(th),
                        cx + rr2 * (float)Math.Cos(th), cy + rr2 * (float)Math.Sin(th));
                }
            }
        }

        /// 双壳类：放射肋 + 外缘
        static void DrawShell(Graphics g, float cx, float cy, float r, float rot, Color c)
        {
            int n = 9;
            var tips = new PointF[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double a = rot + Math.PI * (0.12 + 0.76 * i / (double)n);
                tips[i] = new PointF(cx + r * (float)Math.Cos(a), cy + r * 0.72f * (float)Math.Sin(a));
            }
            using (var p = new Pen(c, 1.1f))
            {
                for (int i = 0; i <= n; i++) g.DrawLine(p, cx, cy, tips[i].X, tips[i].Y);
                g.DrawLines(p, tips);
            }
        }

        /// 三叶虫：外框 + 中轴 + 体节
        static void DrawTrilobite(Graphics g, float cx, float cy, float r, Color c)
        {
            float w = r * 0.62f, h = r * 1.1f;
            using (var p = new Pen(c, 1f))
            {
                g.DrawEllipse(p, cx - w, cy - h, w * 2, h * 2);
                g.DrawLine(p, cx, cy - h + 1, cx, cy + h - 1);
                for (int i = 1; i <= 5; i++)
                {
                    float yy = cy - h + h * 2f * i / 6f;
                    float k = (yy - cy) / h;
                    float half = w * (float)Math.Sqrt(Math.Max(0.05, 1 - k * k)) * 0.94f;
                    g.DrawLine(p, cx - half, yy, cx + half, yy);
                }
                g.DrawArc(p, cx - w * 0.92f, cy - h, w * 1.84f, h * 0.95f, 25, 130);
            }
        }

        void DrawPanel(Graphics g)
        {
            var r = _areaPnl;
            using (var path = RoundRect(r, 9))
            {
                using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                using (var pn = new Pen(Color.FromArgb(221, 208, 180))) g.DrawPath(pn, path);
            }

            var oldClip = g.Clip;
            g.SetClip(r);

            int x = r.Left + 16;
            int w = r.Width - 32;

            if (_selLayer >= 0 && _selLayer < _layers.Count)
            {
                DrawLayerPanel(g, _layers[_selLayer], x, r.Top + 14, w);
            }
            else
            {
                DrawReport(g, x, r.Top + 14, w);
            }

            g.Clip = oldClip;
        }

        void DrawBigFiles(Graphics g)
        {
            int x = 24;
            int w = ClientSize.Width - 48;
            int top = 74;

            Txt(g, "大文件", _fHead, new Point(x, top), P.Ink, TextFormatFlags.NoPrefix);
            string sub = "≥ " + _bigThresh + " MB · " + _bigRoot;
            Txt(g, sub, _fSmall, new Point(x + 96, top + 3), P.InkFaint, TextFormatFlags.NoPrefix);

            if (!_bigScanning && _bigFiles.Count > 0)
            {
                string cnt = _bigFiles.Count.ToString("N0") + " 个 · 共 " + FmtSize(_bigTotalBytes);
                Txt(g, cnt, _fSmall, new Rectangle(x + 96 + 210, top, w - 96 - 210, 20), P.Accent,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            int listTop = top + 32;
            int listBottom = ClientSize.Height - 46;
            int listH = listBottom - listTop;
            int rowH = 40;

            if (_bigScanning)
            {
                string dots = new string('.', _dots);
                string sc = _bigScanner != null ? _bigScanner.Scanned.ToString("N0") : "0";
                Txt(g, "正在扫描大文件" + dots + " · 已扫 " + sc + " 个文件",
                    _fBody, new Rectangle(x, listTop + 40, w, 26), P.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            if (_bigFiles.Count == 0)
            {
                Txt(g, "没有找到 ≥ " + _bigThresh + " MB 的文件。",
                    _fBody, new Rectangle(x, listTop + 40, w, 26), P.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int count = _bigFiles.Count;
            int maxScroll = Math.Max(0, count * rowH - listH);
            if (_bigScroll > maxScroll) _bigScroll = maxScroll;
            if (_bigScroll < 0) _bigScroll = 0;

            var vis = new Rectangle(x - 6, listTop, w + 12, listH);

            for (int i = 0; i < count; i++)
            {
                int ry = listTop + i * rowH - _bigScroll;
                if (ry + rowH < listTop || ry > listBottom) continue;
                var it = _bigFiles[i];
                bool sel = (i == _bigSel);

                var rowR = Rectangle.Intersect(new Rectangle(x - 6, ry, w + 12, rowH), vis);
                if (sel)
                    using (var br = new SolidBrush(Color.FromArgb(34, P.Accent.R, P.Accent.G, P.Accent.B)))
                        g.FillRectangle(br, rowR);
                else if (i % 2 == 0)
                    using (var br = new SolidBrush(Color.FromArgb(20, 160, 140, 100)))
                        g.FillRectangle(br, rowR);

                // 类型徽章
                var brc = Rectangle.Intersect(new Rectangle(x + 8, ry + 12, 48, 16), vis);
                if (!brc.IsEmpty)
                {
                    using (var path = RoundRect(brc, 3))
                    {
                        using (var br = new SolidBrush(Color.FromArgb(28, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                            g.FillPath(br, path);
                        using (var pn = new Pen(Color.FromArgb(120, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                            g.DrawPath(pn, path);
                    }
                    Txt(g, Types.Names[it.Type], _fSmall,
                        new Rectangle(brc.X, brc.Y, brc.Width, brc.Height), Types.Colors[it.Type],
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                // 第一行：文件名 + 大小
                var nr = Rectangle.Intersect(new Rectangle(x + 64, ry + 3, w - 64 - 180, 20), vis);
                if (!nr.IsEmpty)
                    Txt(g, it.Name, _fBody, nr, P.Ink,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                var sr = Rectangle.Intersect(new Rectangle(x + w - 176, ry + 3, 160, 20), vis);
                if (!sr.IsEmpty)
                    Txt(g, FmtSize(it.Size), _fNum, sr, P.Accent,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                // 第二行：路径 + 日期
                var pr = Rectangle.Intersect(new Rectangle(x + 64, ry + 22, w - 64 - 92, 16), vis);
                if (!pr.IsEmpty)
                    Txt(g, it.Path, _fSmall, pr, P.InkFaint,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                var dr = Rectangle.Intersect(new Rectangle(x + w - 88, ry + 22, 76, 16), vis);
                if (!dr.IsEmpty)
                    Txt(g, it.MTime.ToString("yyyy-MM-dd"), _fSmall, dr, P.InkFaint,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            if (maxScroll > 0)
            {
                int barH = Math.Max(24, (int)(listH * (listH / (double)(count * rowH))));
                int barY = listTop + (int)((listH - barH) * (_bigScroll / (double)maxScroll));
                using (var br = new SolidBrush(Color.FromArgb(70, 160, 140, 100)))
                    g.FillRectangle(br, ClientSize.Width - 30, barY, 3, barH);
            }
        }

        void DrawBigDialog(Graphics g)
        {
            using (var br = new SolidBrush(Color.FromArgb(110, 40, 32, 20)))
                g.FillRectangle(br, 0, 0, ClientSize.Width, ClientSize.Height);

            int dw = 420, dh = 230;
            int dx = (ClientSize.Width - dw) / 2;
            int dy = (ClientSize.Height - dh) / 2 - 30;
            _dlgRect = new Rectangle(dx, dy, dw, dh);

            using (var path = RoundRect(_dlgRect, 12))
            {
                using (var br = new SolidBrush(P.Paper1)) g.FillPath(br, path);
                using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
            }

            Txt(g, "查找大文件", _fHead, new Point(dx + 30, dy + 26), P.Ink, TextFormatFlags.NoPrefix);
            Txt(g, "找出大于多少 MB 的文件？", _fSmall, new Point(dx + 30, dy + 60), P.InkFaint, TextFormatFlags.NoPrefix);

            _dlgInput = new Rectangle(dx + 30, dy + 96, 160, 36);
            using (var path = RoundRect(_dlgInput, 6))
            {
                using (var br = new SolidBrush(Color.White)) g.FillPath(br, path);
                using (var pn = new Pen(P.Accent)) g.DrawPath(pn, path);
            }
            var numR = new Rectangle(_dlgInput.X + 10, _dlgInput.Y, _dlgInput.Width - 16, 36);
            Txt(g, _bigThresh, _fNum, numR, P.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            Txt(g, "MB", _fBody, new Rectangle(dx + 198, dy + 96, 44, 36), P.InkSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (_dots % 2 == 0)
            {
                int cx = numR.Right + 2;
                using (var pn = new Pen(P.Ink)) g.DrawLine(pn, cx, _dlgInput.Y + 8, cx, _dlgInput.Y + 28);
            }

            _dlgOk = new Rectangle(dx + 30, dy + 158, 110, 38);
            using (var path = RoundRect(_dlgOk, 6))
            {
                using (var br = new SolidBrush(P.Accent)) g.FillPath(br, path);
            }
            Txt(g, "确定", _fBody, _dlgOk, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            _dlgCancel = new Rectangle(dx + 152, dy + 158, 110, 38);
            using (var path = RoundRect(_dlgCancel, 6))
            {
                using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
            }
            Txt(g, "取消", _fBody, _dlgCancel, P.InkSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        void DrawReport(Graphics g, int x, int y, int w)
        {
            Txt(g, "考古报告", _fHead, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
            y += 30;
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 14;

            if (_data == null || _data.TotalFiles == 0)
            {
                Txt(g, "还没有挖过。", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                y += 24;
                Txt(g, "选一个盘，点「开始挖掘」。", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                return;
            }

            var oldest = _data.Oldest.Count > 0 ? _data.Oldest[0] : null;
            var biggest = _data.Biggest.Count > 0 ? _data.Biggest[0] : null;
            Layer burst = null;
            foreach (var L in _layers) if (burst == null || L.Count > burst.Count) burst = L;

            y = Block(g, x, y, w, "最久未触碰", oldest);
            y = Block(g, x, y, w, "体积最大", biggest);
            if (burst != null)
            {
                Txt(g, "单日爆发", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                y += 19;
                Txt(g, burst.Sub, _fBody, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
                y += 19;
                Txt(g, burst.Count.ToString("N0") + " 个文件", _fSmall, new Point(x, y), P.Accent, TextFormatFlags.NoPrefix);
                y += 30;
            }

            y += 6;
            using (var pn = new Pen(Color.FromArgb(230, 220, 198))) g.DrawLine(pn, x, y, x + w, y);
            y += 12;
            Txt(g, "总计", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 18;
            Txt(g, _data.TotalFiles.ToString("N0") + " 个文件 · " + FmtSize(_data.TotalBytes),
                _fBody, new Point(x, y), P.InkSoft, TextFormatFlags.NoPrefix);
            y += 22;
            Txt(g, _data.Root, _fMono, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 26;
            Txt(g, "点左边任意一层，摊开那段时间。", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
        }

        int Block(Graphics g, int x, int y, int w, string title, FileItem it)
        {
            Txt(g, title, _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 19;
            if (it == null)
            {
                Txt(g, "—", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                return y + 30;
            }
            var rc = new Rectangle(x, y, w, 18);
            Txt(g, it.Name, _fBody, rc, P.Ink,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += 19;
            string sub = FmtSize(it.Size) + " · " + DaysAgo(it.MTime) + " 天没动";
            Txt(g, sub, _fSmall, new Point(x, y), P.Accent, TextFormatFlags.NoPrefix);
            return y + 30;
        }

        void DrawLayerPanel(Graphics g, Layer L, int x, int y, int w)
        {
            BuildPanel();

            Txt(g, L.Label, _fHead, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
            y += 27;
            Txt(g, L.Count.ToString("N0") + " 个文件 · " + FmtSize(L.Bytes) + " · " + L.Sub,
                _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 22;

            // ── 排序方式 ──
            _sortRects.Clear();
            string[] sortNames = { "按大小", "按时间", "按类型" };
            int sx = x;
            for (int i = 0; i < sortNames.Length; i++)
            {
                var rc = new Rectangle(sx, y, 62, 22);
                bool on = _sortMode == i;
                using (var path = RoundRect(rc, 4))
                {
                    using (var br = new SolidBrush(on ? P.Accent : Color.FromArgb(26, 160, 140, 100)))
                        g.FillPath(br, path);
                    using (var pn = new Pen(on ? P.Accent : Color.FromArgb(190, 214, 198, 170)))
                        g.DrawPath(pn, path);
                }
                Txt(g, sortNames[i], _fSmall, rc, on ? Color.White : P.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                _sortRects.Add(rc);
                sx += 68;
            }
            y += 32;

            // ── 类型分布（点一下只看这一类，再点取消）──
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 10;
            _legendRects.Clear();
            _legendKeys.Clear();
            int tx = x;
            for (int k = 0; k < 10; k++)
            {
                if (L.Types[k] == 0) continue;
                string s = Types.Names[k] + " " + L.Types[k].ToString("N0");
                int sw = MeasureTxt(g, s, _fSmall).Width + 28;
                if (tx + sw > x + w)
                {
                    tx = x;
                    y += 20;
                }
                bool on = _typeFilter == k;
                var cell = new Rectangle(tx, y - 2, Math.Min(sw, x + w - tx), 18);
                if (on)
                {
                    using (var path = RoundRect(cell, 3))
                    {
                        using (var br = new SolidBrush(Color.FromArgb(40, Types.Colors[k].R, Types.Colors[k].G, Types.Colors[k].B)))
                            g.FillPath(br, path);
                        using (var pn = new Pen(Color.FromArgb(180, Types.Colors[k].R, Types.Colors[k].G, Types.Colors[k].B)))
                            g.DrawPath(pn, path);
                    }
                }
                using (var br = new SolidBrush(Types.Colors[k]))
                    g.FillRectangle(br, tx + 4, y + 1, 10, 10);
                Txt(g, s, _fSmall, new Point(tx + 18, y - 2), on ? P.Ink : P.InkSoft, TextFormatFlags.NoPrefix);
                _legendRects.Add(cell);
                _legendKeys.Add(k);
                tx += sw + 6;
            }
            y += 26;
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 10;

            _rowY.Clear();
            int rowH = RowH;
            int listTop = y;
            _rowYBase = listTop;
            int listH = _areaPnl.Bottom - 14 - listTop;
            int count = _panel.Count;
            int maxScroll = Math.Max(0, count * rowH - listH);
            if (_fileScroll > maxScroll) _fileScroll = maxScroll;
            if (_fileScroll < 0) _fileScroll = 0;

            if (count == 0)
            {
                Txt(g, _typeFilter >= 0 ? "这一类没有文件。" : "这一层没有留存文件。",
                    _fSmall, new Point(x, listTop + 6), P.InkFaint, TextFormatFlags.NoPrefix);
                return;
            }

            var clip = new Rectangle(x, listTop, w, listH);
            var oldClip = g.Clip;
            g.SetClip(clip);

            // 只画可见的行（层里可能有几万个文件，全量遍历会拖慢拖动）
            int first = Math.Max(0, _fileScroll / rowH);
            int last = Math.Min(count - 1, (_fileScroll + listH) / rowH);
            for (int i = first; i <= last; i++)
            {
                int ry = listTop + i * rowH - _fileScroll;
                _rowY.Add(ry);
                var it = _panel[i];
                if (i % 2 == 0)
                    using (var br = new SolidBrush(Color.FromArgb(24, 160, 140, 100)))
                        g.FillRectangle(br, x - 6, ry, w + 12, rowH);

                // 徽章
                var brc = new Rectangle(x, ry + 7, 48, 17);
                using (var path = RoundRect(brc, 3))
                {
                    using (var br = new SolidBrush(Color.FromArgb(28, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                        g.FillPath(br, path);
                    using (var pn = new Pen(Color.FromArgb(120, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                        g.DrawPath(pn, path);
                }
                Txt(g, Types.Names[it.Type], _fSmall,
                    new Rectangle(brc.X, brc.Y - 1, brc.Width, brc.Height), Types.Colors[it.Type],
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                var nr = new Rectangle(x + 56, ry + 5, w - 56 - 118, 21);
                Txt(g, it.Name, _fBody, nr, P.Ink,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);

                string meta = FmtSize(it.Size) + " · " + DaysAgo(it.MTime) + "天";
                var mr = new Rectangle(x + w - 114, ry + 5, 114, 21);
                Txt(g, meta, _fSmall, mr, P.InkFaint,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            g.Clip = oldClip;

            if (maxScroll > 0)
            {
                int barH = Math.Max(24, (int)(listH * (listH / (double)(count * rowH))));
                int barY = listTop + (int)((listH - barH) * (_fileScroll / (double)maxScroll));
                using (var br = new SolidBrush(Color.FromArgb(70, 160, 140, 100)))
                    g.FillRectangle(br, _areaPnl.Right - 7, barY, 3, barH);
            }
        }

        void DrawStatus(Graphics g)
        {
            int h = ClientSize.Height;
            using (var pn = new Pen(P.Line)) g.DrawLine(pn, 24, h - 46, ClientSize.Width - 24, h - 46);
            string left;
            if (_bigScanning && _bigScanner != null)
            {
                string dots = new string('.', _dots);
                left = "正在扫描大文件 · " + _bigRoot + " · 已扫 " + _bigScanner.Scanned.ToString("N0") + " 个文件" + dots;
            }
            else if (_bigMode)
            {
                left = "大文件视图 · ≥ " + _bigThresh + " MB · " + _bigRoot;
            }
            else if (_scanning && _scanner != null)
            {
                string dots = new string('.', _dots);
                left = "正在扫描 " + _root + " · 已扫 " + _scanner.Scanned.ToString("N0") + " 个文件" + dots;
            }
            else if (_data != null)
            {
                left = _data.Root + " · " + _data.TotalFiles.ToString("N0") + " 个文件 · " +
                       FmtSize(_data.TotalBytes) + " · 缓存于 " + _data.ScanTime.ToString("MM-dd HH:mm");
            }
            else
            {
                left = "还没挖过 · 选一个盘开始";
            }
            Txt(g, left, _fSmall, new Rectangle(24, h - 38, ClientSize.Width - 240, 22),
                P.InkFaint, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            string right = _bigMode ? "双击开文件 · 右键定位" : "按住拖动日期线 · 双击开文件 · 右键定位";
            Txt(g, right, _fSmall, new Rectangle(ClientSize.Width - 340, h - 38, 316, 22),
                P.InkFaint, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        // ── 工具 ─────────────────────────────────────
        static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static string FmtSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString("0.0") + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString("0.0") + " MB";
            double gb = mb / 1024.0;
            if (gb < 1024) return gb.ToString("0.0") + " GB";
            return (gb / 1024.0).ToString("0.00") + " TB";
        }

        static int DaysAgo(DateTime t)
        {
            return (int)(DateTime.Now - t).TotalDays;
        }
    }
}
