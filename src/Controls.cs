using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyEcFanCtrl
{
    /// <summary>下划线式页签条（主 tab 与设置子导航共用）。</summary>
    internal sealed class TabStrip : Control
    {
        private string[] _items = new string[0];
        private int _selected;
        private int _hover = -1;
        private Rectangle[] _rects = new Rectangle[0];

        public event EventHandler SelectedIndexChanged;

        public TabStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Theme.Surface;
            Font = Theme.Body;
            Height = 34;
        }

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; _rects = new Rectangle[_items.Length]; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = value;
                if (v < 0 || v >= _items.Length) v = 0;
                if (v != _selected) { _selected = v; Invalidate(); }
            }
        }

        private void LayoutTabs()
        {
            _rects = new Rectangle[_items.Length];
            int x = 4;
            using (Graphics g = CreateGraphics())
            {
                for (int i = 0; i < _items.Length; i++)
                {
                    Font f = i == _selected ? Theme.BodyBold : Theme.Body;
                    int w = TextRenderer.MeasureText(g, _items[i], f).Width + 24;
                    _rects[i] = new Rectangle(x, 0, w, Height);
                    x += w;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            LayoutTabs();
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            using (Pen pen = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
            for (int i = 0; i < _items.Length && i < _rects.Length; i++)
            {
                Rectangle r = _rects[i];
                bool sel = i == _selected;
                if (sel)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Accent))
                    {
                        g.FillRectangle(b, r.X + 4, Height - 3, r.Width - 8, 2);
                    }
                }
                Color fg = sel ? Theme.Accent : (i == _hover ? Theme.TextPrimary : Theme.TextSecondary);
                TextRenderer.DrawText(g, _items[i], sel ? Theme.BodyBold : Theme.Body, r, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            if (Focused)
            {
                using (Pen p = new Pen(Theme.BorderFocus, 2f))
                {
                    Rectangle fr = _rects[_selected];
                    g.DrawRectangle(p, fr.X + 1, 1, fr.Width - 2, Height - 4);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.X);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Focus();
            int h = HitTest(e.X);
            if (h >= 0 && h != _selected)
            {
                _selected = h;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int want = _selected;
            if (e.KeyCode == Keys.Left) want--;
            else if (e.KeyCode == Keys.Right) want++;
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }
            if (want >= 0 && want < _items.Length && want != _selected)
            {
                _selected = want;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        private int HitTest(int x)
        {
            for (int i = 0; i < _rects.Length; i++)
            {
                if (x >= _rects[i].X && x < _rects[i].Right) return i;
            }
            return -1;
        }
    }

    /// <summary>等分分段控件：外框圆角 6，选中段蓝底白字，段间 1px 竖分隔。SelectedIndex = -1 表示全不选。</summary>
    internal sealed class SegmentBar : Control
    {
        private string[] _items = new string[0];
        private int _selected = -1;
        private int _hover = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Theme.Canvas;
            Font = Theme.Body;
            Height = 36;
        }

        public string[] Items
        {
            get { return _items; }
            set { _items = value ?? new string[0]; if (_selected >= _items.Length) _selected = -1; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = value;
                if (v >= _items.Length) v = -1;
                if (v < -1) v = -1;
                if (v != _selected) { _selected = v; Invalidate(); }
            }
        }

        public void SetSelectedSilently(int index)
        {
            if (index >= _items.Length) index = -1;
            if (index < -1) index = -1;
            _selected = index;
            Invalidate();
        }

        private Rectangle SegmentRect(int i)
        {
            if (_items.Length == 0) return Rectangle.Empty;
            int w = (Width - 1) / _items.Length;
            return new Rectangle(1 + i * w, 1, (i == _items.Length - 1) ? (Width - 2 - i * w) : w, Height - 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath clip = Theme.RoundRect(outer, 6))
            {
                g.SetClip(clip, CombineMode.Replace);
                using (SolidBrush bg = new SolidBrush(Enabled ? Theme.Surface : Theme.BtnDisabledBg))
                {
                    g.FillRectangle(bg, outer);
                }
                for (int i = 0; i < _items.Length; i++)
                {
                    Rectangle r = SegmentRect(i);
                    bool sel = i == _selected;
                    if (sel)
                    {
                        using (SolidBrush b = new SolidBrush(Enabled ? Theme.Accent : Theme.Gray400))
                        {
                            g.FillRectangle(b, r);
                        }
                    }
                    else if (i == _hover && Enabled)
                    {
                        using (SolidBrush b = new SolidBrush(Theme.Hover))
                        {
                            g.FillRectangle(b, r);
                        }
                    }
                    if (i > 0)
                    {
                        using (Pen p = new Pen(Theme.BorderSubtle, 1f))
                        {
                            g.DrawLine(p, r.X, r.Y, r.X, r.Bottom);
                        }
                    }
                    Color fg = sel ? Theme.TextOnAccent
                              : (!Enabled ? Theme.TextDisabled : Theme.TextPrimary);
                    TextRenderer.DrawText(g, _items[i], sel ? Theme.BodyBold : Theme.Body, r, fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            g.ResetClip();
            g.SmoothingMode = SmoothingMode.None;
            Theme.DrawRounded(g, outer, 6, Enabled ? Theme.BorderDefault : Theme.BtnDisabledBorder, 1f);
            if (Focused)
            {
                Theme.DrawRounded(g, new Rectangle(0, 0, Width - 1, Height - 1), 6, Theme.BorderFocus, 2f);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = HitTest(e.X);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !Enabled) return;
            Focus();
            int h = HitTest(e.X);
            if (h >= 0 && h != _selected)
            {
                _selected = h;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Left || keyData == Keys.Right || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Enabled) return;
            int want = _selected;
            if (e.KeyCode == Keys.Left) want = Math.Max(0, want - 1);
            else if (e.KeyCode == Keys.Right) want = Math.Min(_items.Length - 1, want + 1);
            else return;
            if (want != _selected && want >= 0)
            {
                _selected = want;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        private int HitTest(int x)
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (SegmentRect(i).Contains(x, 1)) return i;
            }
            return -1;
        }
    }

    /// <summary>指标卡（自绘）：标题 / 状态词 / 温度大数 / 功率% / 转速 / 目标%。</summary>
    internal sealed class MetricCard : Control
    {
        private static readonly Color[] NoColors = new Color[0];

        public string Title = "";
        public string StatusWord = "";
        public StatusLevel StatusLevel = StatusLevel.Neutral;
        public string TempText = "—";
        public string PowerText = "—";
        public string RpmText = "—";
        public string TargetText = "";
        public bool HighTemp;
        public bool RpmLinkVisible;

        public event EventHandler RpmLinkClicked;

        private Rectangle _rpmLink = Rectangle.Empty;

        public MetricCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Canvas;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Canvas);
            Rectangle card = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, card, 6, Theme.CardBg);
            Theme.DrawRounded(g, card, 6, Theme.CardBorder, 1f);
            if (HighTemp)
            {
                using (SolidBrush b = new SolidBrush(Theme.Red600))
                {
                    g.FillRectangle(b, 1, 6, 3, card.Height - 13);
                }
            }

            int padL = 13;
            TextRenderer.DrawText(g, Title, Theme.BodyBold, new Point(padL, 10), Theme.TextPrimary);

            if (!string.IsNullOrEmpty(StatusWord))
            {
                Size sw = TextRenderer.MeasureText(g, StatusWord, Theme.Caption);
                TextRenderer.DrawText(g, StatusWord, Theme.Caption,
                    new Point(Width - 12 - sw.Width, 12), Theme.ColorOf(StatusLevel));
            }

            // 温度大字 + 单位
            Size tv = TextRenderer.MeasureText(g, TempText, Theme.Metric);
            int ty = 30;
            TextRenderer.DrawText(g, TempText, Theme.Metric, new Point(padL - 1, ty),
                HighTemp ? Theme.TextDanger : Theme.TextPrimary);
            string unit = "℃";
            Font uf = Theme.Body;
            Size us = TextRenderer.MeasureText(g, unit, uf);
            TextRenderer.DrawText(g, unit, uf, new Point(padL + tv.Width + 2, ty + tv.Height - us.Height - 4),
                Theme.TextSecondary);

            // 功率 / 转速
            int y2 = ty + tv.Height + 4;
            int colHalf = (Width - padL * 2) / 2;
            DrawPair(g, padL, y2, "功率", PowerText, false);
            int y2r = y2;
            if (RpmLinkVisible)
            {
                // 转速未启用：显示 — + 次要链接「显示」
                Size l1 = TextRenderer.MeasureText(g, "转速", Theme.Caption);
                TextRenderer.DrawText(g, "转速", Theme.Caption, new Point(padL + colHalf, y2r + 4), Theme.TextSecondary);
                TextRenderer.DrawText(g, "—", Theme.MetricSm, new Point(padL + colHalf + l1.Width + 8, y2r - 3), Theme.TextTertiary);
                string link = "显示";
                Size lsz = TextRenderer.MeasureText(g, link, Theme.Caption);
                int lx = padL + colHalf + l1.Width + 8 + 22;
                _rpmLink = new Rectangle(lx - 2, y2r + 2, lsz.Width + 6, lsz.Height + 2);
                TextRenderer.DrawText(g, link, Theme.Caption, new Point(lx, y2r + 4), Theme.Accent);
                using (Pen p = new Pen(Theme.Accent, 1f))
                {
                    g.DrawLine(p, _rpmLink.Left + 2, _rpmLink.Bottom - 3, _rpmLink.Right - 2, _rpmLink.Bottom - 3);
                }
            }
            else
            {
                _rpmLink = Rectangle.Empty;
                DrawPair(g, padL + colHalf, y2r, "转速", RpmText, false);
            }

            if (!string.IsNullOrEmpty(TargetText))
            {
                TextRenderer.DrawText(g, TargetText, Theme.Caption, new Point(padL, Height - 22), Theme.TextTertiary);
            }
        }

        private static void DrawPair(Graphics g, int x, int y, string label, string value, bool danger)
        {
            Size ls = TextRenderer.MeasureText(g, label, Theme.Caption);
            TextRenderer.DrawText(g, label, Theme.Caption, new Point(x, y + 4), Theme.TextSecondary);
            TextRenderer.DrawText(g, value, Theme.MetricSm, new Point(x + ls.Width + 8, y - 3),
                danger ? Theme.TextDanger : Theme.TextPrimary);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = (!_rpmLink.IsEmpty && _rpmLink.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e) { Cursor = Cursors.Default; }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_rpmLink.IsEmpty && _rpmLink.Contains(e.Location))
            {
                if (RpmLinkClicked != null) RpmLinkClicked(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>底部 28px 状态条：左两块状态（点+文字），右对齐消隐消息（可带一个动作链接）。</summary>
    internal sealed class StatusBar : Control
    {
        private string _ecText = "EC 初始化中";
        private StatusLevel _ecLevel = StatusLevel.Neutral;
        private string _wdtText = "看门狗 —";
        private StatusLevel _wdtLevel = StatusLevel.Neutral;

        private string _msg = "";
        private StatusLevel _msgLevel = StatusLevel.Neutral;
        private string _actionText = "";
        private string _actionId = "";
        private Rectangle _actionRect = Rectangle.Empty;
        private bool _actionHover;
        private readonly Timer _hideTimer = new Timer();

        public event EventHandler ActionClicked;

        public StatusBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 28;
            BackColor = Theme.Surface;
            _hideTimer.Interval = 250;
            _hideTimer.Tick += delegate
            {
                if (_autoHideMs <= 0) { _hideTimer.Stop(); return; }
                _autoHideMs -= 250;
                if (_autoHideMs <= 0)
                {
                    _hideTimer.Stop();
                    _autoHideMs = 0;
                    _msg = ""; _actionText = ""; _actionId = ""; _actionRect = Rectangle.Empty;
                    Invalidate();
                }
            };
        }

        private int _autoHideMs;

        public string EcText { get { return _ecText; } }
        public StatusLevel EcLevel { get { return _ecLevel; } }
        public string WdtText { get { return _wdtText; } }
        public StatusLevel WdtLevel { get { return _wdtLevel; } }
        public string Message { get { return _msg; } }
        public StatusLevel MessageLevel { get { return _msgLevel; } }
        /// <summary>当前右侧动作链接的显式标识（点击时由调用方按它分派，不依赖文案）。</summary>
        public string ActionId { get { return _actionId; } }

        public void SetEc(StatusLevel level, string text)
        {
            _ecLevel = level; _ecText = text; Invalidate();
        }

        public void SetWdt(StatusLevel level, string text)
        {
            _wdtLevel = level; _wdtText = text; Invalidate();
        }

        public void ShowMessage(StatusLevel level, string text, int autoHideMs, string actionText, string actionId = null)
        {
            _msgLevel = level; _msg = text ?? ""; _actionText = actionText ?? ""; _actionId = actionId ?? "";
            _autoHideMs = autoHideMs;
            _hideTimer.Stop();
            if (autoHideMs > 0) _hideTimer.Start();
            Invalidate();
        }

        public void ClearMessage()
        {
            _msg = ""; _actionText = ""; _actionId = ""; _autoHideMs = 0; _hideTimer.Stop();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            using (Pen p = new Pen(Theme.BorderSubtle, 1f))
            {
                g.DrawLine(p, 0, 0, Width, 0);
            }
            int x = 12;
            x = DrawBlock(g, x, _ecLevel, _ecText);
            x += 16;
            x = DrawBlock(g, x, _wdtLevel, _wdtText);
            int leftLimit = x + 10;      // 左侧状态区之后才允许画消息，避免文字压在一起

            if (!string.IsNullOrEmpty(_msg))
            {
                int rightLimit = Width - 12;
                _actionRect = Rectangle.Empty;
                if (!string.IsNullOrEmpty(_actionText))
                {
                    // 动作链接永远贴右，消息在剩余宽度内以省略号截断
                    Size asz = TextRenderer.MeasureText(g, _actionText, Theme.Caption);
                    int ax = rightLimit - asz.Width;
                    _actionRect = new Rectangle(ax - 2, 5, asz.Width + 8, 20);
                    TextRenderer.DrawText(g, _actionText, Theme.Caption, new Point(ax, 7), Theme.Accent);
                    rightLimit = ax - 10;
                }
                int avail = rightLimit - leftLimit;
                if (avail > 24)
                {
                    Rectangle mr = new Rectangle(leftLimit, 5, avail, 20);
                    TextRenderer.DrawText(g, _msg, Theme.Caption, mr, Theme.ColorOf(_msgLevel),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
            else
            {
                _actionRect = Rectangle.Empty;
            }
        }

        private static int DrawBlock(Graphics g, int x, StatusLevel level, string text)
        {
            Theme.FillDot(g, x, 10, Theme.ColorOf(level), 8);
            Size sz = TextRenderer.MeasureText(g, text, Theme.Body);
            TextRenderer.DrawText(g, text, Theme.Body, new Point(x + 13, 5), Theme.TextSecondary);
            return x + 13 + sz.Width;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = !_actionRect.IsEmpty && _actionRect.Contains(e.Location);
            if (h != _actionHover) { _actionHover = h; Cursor = h ? Cursors.Hand : Cursors.Default; }
        }

        protected override void OnMouseLeave(EventArgs e) { Cursor = Cursors.Default; _actionHover = false; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_actionRect.IsEmpty && _actionRect.Contains(e.Location))
            {
                if (ActionClicked != null) ActionClicked(this, EventArgs.Empty);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _hideTimer.Stop(); _hideTimer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
