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
            using (var bg = new LinearGradientBrush(rc, P.Paper1, P.Paper2, 90f))
                g.FillRectangle(bg, rc);
            using (var tb = new TextureBrush(_noise))
                g.FillRectangle(tb, rc);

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
            if (!_bigMode) DrawHover(g);
            if (_bigDialog) DrawBigDialog(g);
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
                Size sz = TextRenderer.MeasureText(t, _fBody);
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
                        TextRenderer.DrawText(g, t, _fBody, rect, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                    else
                    {
                        using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                        using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
                        TextRenderer.DrawText(g, t, _fBody, rect, P.InkSoft,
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
                    TextRenderer.DrawText(g, "找大文件", _fBody, _btnBig, P.InkSoft,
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
                        TextRenderer.DrawText(g, "清除缓存", _fBody, _btnClear, P.InkSoft,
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
                TextRenderer.DrawText(g, txt, _fBody, _btn, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            using (var pn = new Pen(P.Line))
                g.DrawLine(pn, 24, 62, ClientSize.Width - 24, 62);
        }

        void DrawTimeline(Graphics g)
        {
            var area = _areaTl;
            int scroll = _scrollY;
            int maxScroll = Math.Max(0, _contentH - (area.Height - 12));
            if (scroll > maxScroll) scroll = maxScroll;
            _scrollY = scroll;

            int bandX = area.Left + 76;
            int bandW = area.Width - 76 - 14;
            int bandRight = bandX + bandW;
            int typeW = 16;

            if (_scanning && _data == null)
            {
                TextRenderer.DrawText(g, "正在往下挖……", _fHead,
                    new Rectangle(area.Left, area.Top + 120, area.Width, 30), P.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            if (_layers.Count == 0)
            {
                TextRenderer.DrawText(g, "选一个盘，按下「开始挖掘」。", _fHead,
                    new Rectangle(area.Left, area.Top + 100, area.Width, 30), P.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, "第一次要扫几分钟，之后会缓存。", _fBody,
                    new Rectangle(area.Left, area.Top + 132, area.Width, 26), P.InkFaint,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int y = area.Top + 6 - scroll;
            int lastLabelY = -999;
            int n = _layers.Count;

            for (int i = 0; i < n; i++)
            {
                int hh = _hgt[i];
                int top = y + _top[i];
                if (top + hh < area.Top) { continue; }
                if (top > area.Bottom) break;

                Layer L = _layers[i];
                double t = n <= 1 ? 0 : (double)i / (n - 1);
                Color baseCol = P.Mix(P.LayerNew, P.LayerOld, t);
                if (i == _hoverLayer) baseCol = P.Mix(baseCol, Color.White, 0.18);

                var band = new Rectangle(bandX, top, bandW - typeW - 4, hh);
                using (var br = new SolidBrush(baseCol)) g.FillRectangle(br, band);

                // 类型比例条
                int tbx = band.Right + 4;
                if (L.Count > 0)
                {
                    double acc = 0;
                    for (int k = 0; k < 10; k++)
                    {
                        if (L.Types[k] == 0) continue;
                        int sh = (int)Math.Round(hh * (L.Types[k] / (double)L.Count));
                        if (sh < 1) sh = 1;
                        int yy = top + (int)Math.Round(acc);
                        int hh2 = Math.Min(sh, top + hh - yy);
                        if (hh2 > 0)
                            using (var br = new SolidBrush(Types.Colors[k]))
                                g.FillRectangle(br, new Rectangle(tbx, yy, typeW, hh2));
                        acc += L.Types[k] / (double)L.Count;
                    }
                }

                // 层内文件点
                if (hh >= 12 && band.Width > 100)
                {
                    int dots = Math.Min(34, Math.Max(3, L.Count / 3));
                    double frac = L.Count / (double)Math.Max(1, MaxCount());
                    for (int k = 0; k < dots; k++)
                    {
                        uint hv = (uint)(i * 2654435761u + k * 40503u + 17);
                        int px = band.Left + 8 + (int)(hv % (uint)Math.Max(1, band.Width - 20));
                        uint hv2 = hv * 1103515245u + 12345u;
                        int py = band.Top + 3 + (int)(hv2 % (uint)Math.Max(1, hh - 6));
                        int a = (int)(40 + 55 * frac);
                        using (var br = new SolidBrush(Color.FromArgb(Math.Min(150, a), 60, 44, 24)))
                            g.FillRectangle(br, px, py, 3, 3);
                    }
                }

                if (i == _selLayer)
                {
                    using (var pn = new Pen(P.Accent, 2f)) g.DrawRectangle(pn, band);
                    using (var br = new SolidBrush(P.Accent))
                        g.FillPolygon(br, new Point[] {
                            new Point(bandX - 7, top + hh/2 - 4),
                            new Point(bandX - 7, top + hh/2 + 4),
                            new Point(bandX - 1, top + hh/2)
                        });
                }

                int cy = top + hh / 2;
                if (cy - lastLabelY >= 13)
                {
                    lastLabelY = cy;
                    var lr = new Rectangle(area.Left, cy - 8, 68, 16);
                    TextRenderer.DrawText(g, L.Label, _fSmall, lr, i == _selLayer ? P.Accent : P.InkFaint,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            // 时间轴竖线
            using (var pn = new Pen(Color.FromArgb(70, 160, 140, 100)))
                g.DrawLine(pn, area.Left + 72, area.Top + 6, area.Left + 72, Math.Min(area.Bottom, y + _top[n - 1] + _hgt[n - 1]));
        }

        int MaxCount()
        {
            int m = 1;
            foreach (var L in _layers) if (L.Count > m) m = L.Count;
            return m;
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

            TextRenderer.DrawText(g, "大文件", _fHead, new Point(x, top), P.Ink, TextFormatFlags.NoPrefix);
            string sub = "≥ " + _bigThresh + " MB · " + _bigRoot;
            TextRenderer.DrawText(g, sub, _fSmall, new Point(x + 96, top + 3), P.InkFaint, TextFormatFlags.NoPrefix);

            if (!_bigScanning && _bigFiles.Count > 0)
            {
                string cnt = _bigFiles.Count.ToString("N0") + " 个 · 共 " + FmtSize(_bigTotalBytes);
                TextRenderer.DrawText(g, cnt, _fSmall, new Rectangle(x + 96 + 210, top, w - 96 - 210, 20), P.Accent,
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
                TextRenderer.DrawText(g, "正在扫描大文件" + dots + " · 已扫 " + sc + " 个文件",
                    _fBody, new Rectangle(x, listTop + 40, w, 26), P.InkSoft,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                return;
            }
            if (_bigFiles.Count == 0)
            {
                TextRenderer.DrawText(g, "没有找到 ≥ " + _bigThresh + " MB 的文件。",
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
                    TextRenderer.DrawText(g, Types.Names[it.Type], _fSmall,
                        new Rectangle(brc.X, brc.Y, brc.Width, brc.Height), Types.Colors[it.Type],
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                // 第一行：文件名 + 大小
                var nr = Rectangle.Intersect(new Rectangle(x + 64, ry + 3, w - 64 - 180, 20), vis);
                if (!nr.IsEmpty)
                    TextRenderer.DrawText(g, it.Name, _fBody, nr, P.Ink,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                var sr = Rectangle.Intersect(new Rectangle(x + w - 176, ry + 3, 160, 20), vis);
                if (!sr.IsEmpty)
                    TextRenderer.DrawText(g, FmtSize(it.Size), _fNum, sr, P.Accent,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                // 第二行：路径 + 日期
                var pr = Rectangle.Intersect(new Rectangle(x + 64, ry + 22, w - 64 - 92, 16), vis);
                if (!pr.IsEmpty)
                    TextRenderer.DrawText(g, it.Path, _fSmall, pr, P.InkFaint,
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
                var dr = Rectangle.Intersect(new Rectangle(x + w - 88, ry + 22, 76, 16), vis);
                if (!dr.IsEmpty)
                    TextRenderer.DrawText(g, it.MTime.ToString("yyyy-MM-dd"), _fSmall, dr, P.InkFaint,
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

            TextRenderer.DrawText(g, "查找大文件", _fHead, new Point(dx + 30, dy + 26), P.Ink, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "找出大于多少 MB 的文件？", _fSmall, new Point(dx + 30, dy + 60), P.InkFaint, TextFormatFlags.NoPrefix);

            _dlgInput = new Rectangle(dx + 30, dy + 96, 160, 36);
            using (var path = RoundRect(_dlgInput, 6))
            {
                using (var br = new SolidBrush(Color.White)) g.FillPath(br, path);
                using (var pn = new Pen(P.Accent)) g.DrawPath(pn, path);
            }
            var numR = new Rectangle(_dlgInput.X + 10, _dlgInput.Y, _dlgInput.Width - 16, 36);
            TextRenderer.DrawText(g, _bigThresh, _fNum, numR, P.Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "MB", _fBody, new Rectangle(dx + 198, dy + 96, 44, 36), P.InkSoft,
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
            TextRenderer.DrawText(g, "确定", _fBody, _dlgOk, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            _dlgCancel = new Rectangle(dx + 152, dy + 158, 110, 38);
            using (var path = RoundRect(_dlgCancel, 6))
            {
                using (var br = new SolidBrush(P.Panel)) g.FillPath(br, path);
                using (var pn = new Pen(P.Line)) g.DrawPath(pn, path);
            }
            TextRenderer.DrawText(g, "取消", _fBody, _dlgCancel, P.InkSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        void DrawReport(Graphics g, int x, int y, int w)
        {
            TextRenderer.DrawText(g, "考古报告", _fHead, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
            y += 30;
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 14;

            if (_data == null || _data.TotalFiles == 0)
            {
                TextRenderer.DrawText(g, "还没有挖过。", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                y += 24;
                TextRenderer.DrawText(g, "选一个盘，点「开始挖掘」。", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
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
                TextRenderer.DrawText(g, "单日爆发", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                y += 19;
                TextRenderer.DrawText(g, burst.Sub, _fBody, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
                y += 19;
                TextRenderer.DrawText(g, burst.Count.ToString("N0") + " 个文件", _fSmall, new Point(x, y), P.Accent, TextFormatFlags.NoPrefix);
                y += 30;
            }

            y += 6;
            using (var pn = new Pen(Color.FromArgb(230, 220, 198))) g.DrawLine(pn, x, y, x + w, y);
            y += 12;
            TextRenderer.DrawText(g, "总计", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 18;
            TextRenderer.DrawText(g, _data.TotalFiles.ToString("N0") + " 个文件 · " + FmtSize(_data.TotalBytes),
                _fBody, new Point(x, y), P.InkSoft, TextFormatFlags.NoPrefix);
            y += 22;
            TextRenderer.DrawText(g, _data.Root, _fMono, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 26;
            TextRenderer.DrawText(g, "点左边任意一层，摊开那段时间。", _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
        }

        int Block(Graphics g, int x, int y, int w, string title, FileItem it)
        {
            TextRenderer.DrawText(g, title, _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 19;
            if (it == null)
            {
                TextRenderer.DrawText(g, "—", _fBody, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
                return y + 30;
            }
            var rc = new Rectangle(x, y, w, 18);
            TextRenderer.DrawText(g, it.Name, _fBody, rc, P.Ink,
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += 19;
            string sub = FmtSize(it.Size) + " · " + DaysAgo(it.MTime) + " 天没动";
            TextRenderer.DrawText(g, sub, _fSmall, new Point(x, y), P.Accent, TextFormatFlags.NoPrefix);
            return y + 30;
        }

        void DrawLayerPanel(Graphics g, Layer L, int x, int y, int w)
        {
            TextRenderer.DrawText(g, L.Label, _fHead, new Point(x, y), P.Ink, TextFormatFlags.NoPrefix);
            y += 27;
            TextRenderer.DrawText(g, L.Count.ToString("N0") + " 个文件 · " + FmtSize(L.Bytes) + " · " + L.Sub,
                _fSmall, new Point(x, y), P.InkFaint, TextFormatFlags.NoPrefix);
            y += 24;

            // 类型分布
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 10;
            int tx = x;
            for (int k = 0; k < 10; k++)
            {
                if (L.Types[k] == 0) continue;
                using (var br = new SolidBrush(Types.Colors[k]))
                    g.FillRectangle(br, tx, y, 10, 10);
                string s = Types.Names[k] + " " + L.Types[k].ToString("N0");
                TextRenderer.DrawText(g, s, _fSmall, new Point(tx + 14, y - 2), P.InkSoft, TextFormatFlags.NoPrefix);
                tx += 14 + TextRenderer.MeasureText(s, _fSmall).Width + 12;
                if (tx > x + w - 70) { tx = x; y += 20; }
            }
            y += 26;
            using (var pn = new Pen(Color.FromArgb(226, 214, 188))) g.DrawLine(pn, x, y, x + w, y);
            y += 10;

            _rowY.Clear();
            int rowH = 26;
            int listTop = y;
            _rowYBase = listTop;
            int listH = _areaPnl.Bottom - 14 - listTop;
            int count = L.Items.Count;
            int maxScroll = Math.Max(0, count * rowH - listH);
            if (_fileScroll > maxScroll) _fileScroll = maxScroll;
            if (_fileScroll < 0) _fileScroll = 0;

            var clip = new Rectangle(x, listTop, w, listH);
            var oldClip = g.Clip;
            g.SetClip(clip);

            for (int i = 0; i < count; i++)
            {
                int ry = listTop + i * rowH - _fileScroll;
                _rowY.Add(ry);
                if (ry + rowH < listTop || ry > listTop + listH) continue;
                var it = L.Items[i];
                if (i % 2 == 0)
                    using (var br = new SolidBrush(Color.FromArgb(24, 160, 140, 100)))
                        g.FillRectangle(br, x - 6, ry, w + 12, rowH);

                // 徽章
                var brc = new Rectangle(x, ry + 6, 48, 15);
                using (var path = RoundRect(brc, 3))
                {
                    using (var br = new SolidBrush(Color.FromArgb(28, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                        g.FillPath(br, path);
                    using (var pn = new Pen(Color.FromArgb(120, Types.Colors[it.Type].R, Types.Colors[it.Type].G, Types.Colors[it.Type].B)))
                        g.DrawPath(pn, path);
                }
                TextRenderer.DrawText(g, Types.Names[it.Type], _fSmall,
                    new Rectangle(brc.X, brc.Y - 1, brc.Width, brc.Height), Types.Colors[it.Type],
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                var nr = new Rectangle(x + 56, ry + 4, w - 56 - 96, 19);
                TextRenderer.DrawText(g, it.Name, _fBody, nr, P.Ink,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);

                string meta = FmtSize(it.Size) + " · " + DaysAgo(it.MTime) + "天";
                var mr = new Rectangle(x + w - 92, ry + 4, 92, 19);
                TextRenderer.DrawText(g, meta, _fSmall, mr, P.InkFaint,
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
            TextRenderer.DrawText(g, left, _fSmall, new Rectangle(24, h - 38, ClientSize.Width - 240, 22),
                P.InkFaint, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            string right = _bigMode ? "双击开文件 · 右键定位" : "左键挖层 · 双击开文件 · 右键定位";
            TextRenderer.DrawText(g, right, _fSmall, new Rectangle(ClientSize.Width - 340, h - 38, 316, 22),
                P.InkFaint, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        Rectangle HoverRect()
        {
            if (_hoverLayer < 0 || _hoverLayer >= _layers.Count) return Rectangle.Empty;
            if (_mx < 0 || _mx > _areaTl.Right || _my < _areaTl.Top || _my > _areaTl.Bottom) return Rectangle.Empty;
            int w = 210, h = 74;
            int x = Math.Min(_mx + 16, ClientSize.Width - w - 12);
            int y = _my + 18;
            if (y + h > ClientSize.Height - 50) y = _my - h - 10;
            return new Rectangle(x, y, w, h);
        }

        void DrawHover(Graphics g)
        {
            Rectangle r = HoverRect();
            if (r.IsEmpty) return;
            Layer L = _layers[_hoverLayer];
            string l1 = L.Sub;
            string l2 = L.Count.ToString("N0") + " 个文件 · " + FmtSize(L.Bytes);
            int dominant = 0;
            for (int k = 1; k < 10; k++) if (L.Types[k] > L.Types[dominant]) dominant = k;
            string l3 = "多是" + Types.Names[dominant];

            using (var path = RoundRect(r, 6))
            {
                using (var br = new SolidBrush(Color.FromArgb(255, 252, 246, 232))) g.FillPath(br, path);
                using (var pn = new Pen(Color.FromArgb(200, 190, 170))) g.DrawPath(pn, path);
            }
            TextRenderer.DrawText(g, l1, _fSmall, new Point(r.X + 12, r.Y + 9), P.InkFaint, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, l2, _fBody, new Point(r.X + 12, r.Y + 27), P.Ink, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, l3, _fSmall, new Point(r.X + 12, r.Y + 49), P.Accent, TextFormatFlags.NoPrefix);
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
