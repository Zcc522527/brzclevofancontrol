using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyEcFanCtrl
{
    /// <summary>白底 1px 描边圆角卡片容器。</summary>
    internal sealed class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            Padding = new Padding(1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Canvas);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, 6, Theme.CardBg);
            Theme.DrawRounded(g, r, 6, Theme.CardBorder, 1f);
        }
    }

    /// <summary>温度/风扇曲线（自绘，双缓冲，环形缓冲）。左轴 20–100℃、右轴 0–100%、X 轴 60s 窗。</summary>
    internal sealed class ECChartPanel : Control
    {
        private struct Sample
        {
            public float CpuT, GpuT, CpuP, GpuP;
        }

        private const int Capacity = 480;
        private readonly List<Sample> _s = new List<Sample>();

        public int SampleIntervalMs = 500;
        public bool Paused;

        /// <summary>绘制所需的最小/最大值，用于判断是否需要重绘。</summary>
        public float LastCpuT = -1, LastGpuT = -1, LastCpuP = -1, LastGpuP = -1;

        public ECChartPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        public void AddSample(float cpuT, float gpuT, float cpuP, float gpuP, bool requestRepaint)
        {
            if (Paused) return;
            Sample smp;
            smp.CpuT = cpuT; smp.GpuT = gpuT; smp.CpuP = cpuP; smp.GpuP = gpuP;
            _s.Add(smp);
            if (_s.Count > Capacity) _s.RemoveRange(0, _s.Count - Capacity);
            LastCpuT = cpuT; LastGpuT = gpuT; LastCpuP = cpuP; LastGpuP = gpuP;
            if (requestRepaint) Invalidate();
        }

        public void Clear()
        {
            _s.Clear();
            LastCpuT = LastGpuT = LastCpuP = LastGpuP = -1;
            Invalidate();
        }

        public int Count { get { return _s.Count; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int left = 34, right = 34, top = 8, bottom = 18;
            Rectangle plot = new Rectangle(left, top, Math.Max(10, Width - left - right), Math.Max(10, Height - top - bottom));

            // 网格 + 轴文字
            using (Pen grid = new Pen(Theme.ChartGrid, 1f))
            {
                for (int v = 20; v <= 100; v += 20)
                {
                    int y = TempY(plot, v);
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    string s = v.ToString();
                    Size sz = TextRenderer.MeasureText(g, s, Theme.MetricCaption);
                    TextRenderer.DrawText(g, s, Theme.MetricCaption, new Point(plot.Left - sz.Width - 4, y - sz.Height / 2), Theme.ChartAxisText);
                    string sp = ((v - 20) * 100 / 80).ToString();   // 右轴 0–100%（与左轴同高：20℃↔0%，100℃↔100%）
                    Size szp = TextRenderer.MeasureText(g, sp, Theme.MetricCaption);
                    TextRenderer.DrawText(g, sp, Theme.MetricCaption, new Point(plot.Right + 4, y - szp.Height / 2), Theme.ChartAxisText);
                }
                for (int i = 1; i <= 4; i++)
                {
                    int x = plot.Left + plot.Width * i / 4;
                    g.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                }
            }
            using (Pen axis = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawRectangle(axis, plot);
            }

            int win = Math.Max(2, 60000 / Math.Max(100, SampleIntervalMs));
            int start = Math.Max(0, _s.Count - win);

            if (_s.Count - start < 2)
            {
                string t = "暂无采样";
                Size sz = TextRenderer.MeasureText(g, t, Theme.Caption);
                TextRenderer.DrawText(g, t, Theme.Caption,
                    new Point(plot.Left + (plot.Width - sz.Width) / 2, plot.Top + (plot.Height - sz.Height) / 2), Theme.TextTertiary);
                return;
            }

            // 阈值线：有温度 ≥85 时在 90℃ 画红虚线
            bool hot = false;
            for (int i = start; i < _s.Count; i++)
            {
                if (_s[i].CpuT >= 85 || _s[i].GpuT >= 85) { hot = true; break; }
            }
            if (hot)
            {
                using (Pen dash = new Pen(Theme.ChartThreshold, 1f))
                {
                    dash.DashPattern = new float[] { 4f, 4f };
                    int y = TempY(plot, 90);
                    g.DrawLine(dash, plot.Left, y, plot.Right, y);
                }
            }

            // 功率面积（20% alpha）
            DrawFill(g, plot, win, start, true);
            DrawFill(g, plot, win, start, false);
            // 温度折线
            DrawLine(g, plot, win, start, true);
            DrawLine(g, plot, win, start, false);

            g.SmoothingMode = SmoothingMode.None;
        }

        private int TempY(Rectangle plot, float temp)
        {
            float t = Math.Max(20f, Math.Min(100f, temp));
            return plot.Bottom - (int)Math.Round((t - 20f) / 80f * plot.Height);
        }

        private int PowerY(Rectangle plot, float pct)
        {
            float p = Math.Max(0f, Math.Min(100f, pct));
            return plot.Bottom - (int)Math.Round(p / 100f * plot.Height);
        }

        private int SampleX(Rectangle plot, int idx, int win)
        {
            int fromNewest = _s.Count - 1 - idx;
            return plot.Right - (int)Math.Round((float)fromNewest * plot.Width / (win - 1));
        }

        private void DrawFill(Graphics g, Rectangle plot, int win, int start, bool cpu)
        {
            List<PointF> pts = new List<PointF>();
            for (int i = start; i < _s.Count; i++)
            {
                float p = cpu ? _s[i].CpuP : _s[i].GpuP;
                pts.Add(new PointF(SampleX(plot, i, win), PowerY(plot, p)));
            }
            if (pts.Count < 2) return;
            pts.Add(new PointF(pts[pts.Count - 1].X, plot.Bottom));
            pts.Add(new PointF(pts[0].X, plot.Bottom));
            Color line = cpu ? Theme.ChartCpu : Theme.ChartGpu;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(24, line.R, line.G, line.B)))   // ≈9% alpha（v1.6.1：51→24，满屏时不糊住温度线）
            {
                g.FillPolygon(b, pts.ToArray());
            }
        }

        private void DrawLine(Graphics g, Rectangle plot, int win, int start, bool cpu)
        {
            List<PointF> pts = new List<PointF>();
            for (int i = start; i < _s.Count; i++)
            {
                float t = cpu ? _s[i].CpuT : _s[i].GpuT;
                pts.Add(new PointF(SampleX(plot, i, win), TempY(plot, t)));
            }
            if (pts.Count < 2) return;
            using (Pen pen = new Pen(cpu ? Theme.ChartCpu : Theme.ChartGpu, 2f))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, pts.ToArray());
            }
        }
    }

    /// <summary>7 点曲线小预览（设置页用）。</summary>
    internal sealed class CurveSpark : Control
    {
        public ushort[] CpuT = new ushort[0];
        public ushort[] CpuP = new ushort[0];
        public ushort[] GpuT = new ushort[0];
        public ushort[] GpuP = new ushort[0];

        public CurveSpark()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle plot = new Rectangle(4, 4, Width - 8, Height - 8);
            using (Pen border = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawRectangle(border, plot);
            }
            using (Pen grid = new Pen(Theme.ChartGrid, 1f))
            {
                for (int i = 1; i < 4; i++)
                {
                    int y = plot.Top + plot.Height * i / 4;
                    g.DrawLine(grid, plot.Left + 1, y, plot.Right - 1, y);
                }
            }
            DrawCurve(g, plot, CpuT, CpuP, Theme.ChartCpu);
            DrawCurve(g, plot, GpuT, GpuP, Theme.ChartGpu);
            g.SmoothingMode = SmoothingMode.None;
        }

        private static void DrawCurve(Graphics g, Rectangle plot, ushort[] T, ushort[] P, Color color)
        {
            if (T == null || P == null || T.Length < 2) return;
            PointF[] pts = new PointF[T.Length];
            for (int i = 0; i < T.Length; i++)
            {
                float tx = (Math.Max(30f, Math.Min(95f, (float)T[i])) - 30f) / 65f;
                float px = Math.Max(0f, Math.Min(100f, (float)P[i])) / 100f;
                pts[i] = new PointF(plot.Left + 1 + tx * (plot.Width - 2), plot.Bottom - 1 - px * (plot.Height - 2));
            }
            using (Pen pen = new Pen(color, 1.6f))
            {
                g.DrawLines(pen, pts);
            }
        }
    }
}
