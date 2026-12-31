using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyEcFanCtrl
{
    /// <summary>
    /// 三层令牌（Primitive / Semantic / Component）。全工程唯一允许出现裸色值的地方。
    /// </summary>
    internal static class Theme
    {
        // ---------- 1. Primitive ----------
        public static readonly Color Gray50  = Color.FromArgb(0xF5, 0xF6, 0xF8);
        public static readonly Color Gray100 = Color.FromArgb(0xF0, 0xF3, 0xF7);
        public static readonly Color Gray200 = Color.FromArgb(0xE3, 0xE8, 0xEF);
        public static readonly Color Gray250 = Color.FromArgb(0xED, 0xF0, 0xF4);
        public static readonly Color Gray300 = Color.FromArgb(0xDD, 0xE1, 0xE6);
        public static readonly Color Gray400 = Color.FromArgb(0xC9, 0xCE, 0xD6);
        public static readonly Color Gray500 = Color.FromArgb(0x9A, 0xA1, 0xA9);
        public static readonly Color Gray600 = Color.FromArgb(0x6E, 0x77, 0x81);
        public static readonly Color Gray700 = Color.FromArgb(0x57, 0x60, 0x6A);
        public static readonly Color Gray900 = Color.FromArgb(0x1F, 0x23, 0x28);
        public static readonly Color White   = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static readonly Color Blue500 = Color.FromArgb(0x1A, 0x63, 0xD9);
        public static readonly Color Blue600 = Color.FromArgb(0x15, 0x52, 0xB8);
        public static readonly Color Blue700 = Color.FromArgb(0x10, 0x42, 0x8F);
        public static readonly Color Blue50  = Color.FromArgb(0xEA, 0xF2, 0xFE);
        public static readonly Color Orange600 = Color.FromArgb(0xC2, 0x41, 0x0C);
        public static readonly Color Green700 = Color.FromArgb(0x1A, 0x7F, 0x37);
        public static readonly Color AmberText = Color.FromArgb(0x8A, 0x53, 0x00);
        public static readonly Color AmberBg = Color.FromArgb(0xFF, 0xF4, 0xE5);
        public static readonly Color Red600 = Color.FromArgb(0xB4, 0x23, 0x18);
        public static readonly Color RedBg = Color.FromArgb(0xFD, 0xEC, 0xEC);
        private static readonly Color DisabledBg = Color.FromArgb(0xF2, 0xF3, 0xF5);
        private static readonly Color DisabledBorder = Color.FromArgb(0xE1, 0xE4, 0xE8);

        // ---------- 2. Semantic ----------
        public static Color Canvas { get { return Gray50; } }
        public static Color Surface { get { return White; } }
        public static Color Hover { get { return Gray100; } }
        public static Color Pressed { get { return Gray200; } }
        public static Color Accent { get { return Blue500; } }
        public static Color AccentHover { get { return Blue600; } }
        public static Color AccentPressed { get { return Blue700; } }
        public static Color Info { get { return Blue50; } }
        public static Color TextPrimary { get { return Gray900; } }
        public static Color TextSecondary { get { return Gray700; } }
        public static Color TextTertiary { get { return Gray600; } }
        public static Color TextDisabled { get { return Gray500; } }
        public static Color TextOnAccent { get { return White; } }
        public static Color TextSuccess { get { return Green700; } }
        public static Color TextWarning { get { return AmberText; } }
        public static Color TextDanger { get { return Red600; } }
        public static Color BorderSubtle { get { return Gray300; } }
        public static Color BorderDefault { get { return Gray400; } }
        public static Color BorderFocus { get { return Blue500; } }
        public static Color ChartCpu { get { return Blue500; } }
        public static Color ChartGpu { get { return Orange600; } }
        public static Color ChartGrid { get { return Gray250; } }
        public static Color ChartAxisText { get { return Gray600; } }
        public static Color ChartThreshold { get { return Red600; } }

        // ---------- 3. Component ----------
        public static readonly Color BtnPrimaryBg = Blue500;
        public static readonly Color BtnPrimaryHover = Blue600;
        public static readonly Color BtnPrimaryPressed = Blue700;
        public static readonly Color BtnSecondaryBg = White;
        public static readonly Color BtnSecondaryBorder = Gray400;
        public static readonly Color BtnSecondaryHover = Gray100;
        public static readonly Color BtnDisabledBg = DisabledBg;
        public static readonly Color BtnDisabledFg = Gray500;
        public static readonly Color BtnDisabledBorder = DisabledBorder;
        public static readonly Color CardBg = White;
        public static readonly Color CardBorder = Gray300;
        public static readonly Color InputBg = White;
        public static readonly Color InputBorder = Gray400;
        public static readonly Color InputBorderFocus = Blue500;

        // ---------- 字体阶梯 ----------
        private const string UiFamily = "Microsoft YaHei UI";
        private const string NumFamily = "Consolas";
        public static readonly Font Title = new Font(UiFamily, 13f, FontStyle.Bold);
        public static readonly Font H2 = new Font(UiFamily, 10.5f, FontStyle.Bold);
        public static readonly Font Body = new Font(UiFamily, 9f, FontStyle.Regular);
        public static readonly Font BodyBold = new Font(UiFamily, 9f, FontStyle.Bold);
        public static readonly Font Caption = new Font(UiFamily, 8.25f, FontStyle.Regular);
        public static readonly Font Metric = new Font(NumFamily, 26f, FontStyle.Bold);
        public static readonly Font MetricSm = new Font(NumFamily, 14f, FontStyle.Bold);
        public static readonly Font MetricCaption = new Font(NumFamily, 8.25f, FontStyle.Regular);

        // ---------- 间距 ----------
        public const int Sp4 = 4, Sp8 = 8, Sp12 = 12, Sp16 = 16, Sp24 = 24, Sp32 = 32;

        // ---------- 绘图工具 ----------
        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0)
            {
                return path;
            }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle r, int radius, Color fill)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(fill))
            {
                g.FillPath(b, p);
            }
        }

        public static void DrawRounded(Graphics g, Rectangle r, int radius, Color border, float width)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (Pen pen = new Pen(border, width))
            {
                g.DrawPath(pen, p);
            }
        }

        public static void FillDot(Graphics g, int x, int y, Color color, int size)
        {
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillEllipse(b, x, y, size, size);
            }
        }

        /// <summary>把 Button 统一成规范里的次要按钮（黑白灰，不发光）。</summary>
        public static void StyleSecondary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = BtnSecondaryBorder;
            b.FlatAppearance.MouseOverBackColor = BtnSecondaryHover;
            b.FlatAppearance.MouseDownBackColor = Pressed;
            b.BackColor = BtnSecondaryBg;
            b.ForeColor = TextPrimary;
            b.Font = Body;
            b.Height = 30;
            b.MinimumSize = new Size(72, 30);
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
        }

        public static void StylePrimary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = BtnPrimaryHover;
            b.FlatAppearance.MouseDownBackColor = BtnPrimaryPressed;
            b.BackColor = BtnPrimaryBg;
            b.ForeColor = TextOnAccent;
            b.Font = BodyBold;
            b.Height = 30;
            b.MinimumSize = new Size(72, 30);
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
        }

        public static void StyleInput(Control c)
        {
            c.BackColor = InputBg;
            c.ForeColor = TextPrimary;
            c.Font = Body;
        }

        // 状态色映射（供数据模型使用，不直接散落色值）
        public static Color ColorOf(StatusLevel level)
        {
            switch (level)
            {
                case StatusLevel.Ok: return TextSuccess;
                case StatusLevel.Warn: return TextWarning;
                case StatusLevel.Danger: return TextDanger;
                case StatusLevel.Info: return Accent;
                default: return TextTertiary;
            }
        }
    }

    internal enum StatusLevel
    {
        Neutral,
        Ok,
        Warn,
        Danger,
        Info
    }
}
