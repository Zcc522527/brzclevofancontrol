using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BrzClevoFanControlSetup
{
    /// <summary>安装向导主窗口：固定 540×380，商务蓝白扁平风（无渐变、无阴影）。</summary>
    internal sealed class SetupForm : Form
    {
        public static int LastExitCode = 0;
        private const string Title = "BrzClevoFanControl 安装程序";

        // 视觉规范（简意白稿）
        private static readonly Color HeaderBg = Color.FromArgb(0x0E, 0x2A, 0x52);
        private static readonly Color HeaderLine = Color.FromArgb(0x1B, 0x3F, 0x73);
        private static readonly Color HeaderSub = Color.FromArgb(0xB9, 0xC7, 0xDB);
        private static readonly Color HeaderVer = Color.FromArgb(0x8F, 0xA6, 0xC4);
        private static readonly Color Primary = Color.FromArgb(0x1A, 0x63, 0xD9);
        private static readonly Color PrimaryHover = Color.FromArgb(0x15, 0x52, 0xB8);
        private static readonly Color TextMain = Color.FromArgb(0x1F, 0x29, 0x37);
        private static readonly Color TextSub = Color.FromArgb(0x6B, 0x72, 0x80);
        private static readonly Color BorderCol = Color.FromArgb(0xCB, 0xD5, 0xE1);
        private static readonly Color BarBg = Color.FromArgb(0xE5, 0xE9, 0xF0);

        private static readonly string UiFamily = PickFamily("Microsoft YaHei UI", "Microsoft YaHei", "SimSun");
        private static readonly Font FBody = new Font(UiFamily, 9f, FontStyle.Regular);
        private static readonly Font FSmall = new Font(UiFamily, 8.5f, FontStyle.Regular);
        private static readonly Font FInput = new Font(UiFamily, 10f, FontStyle.Regular);
        private static readonly Font FHeaderTitle = new Font(UiFamily, 18f, FontStyle.Bold);
        private static readonly Font FHeaderSub = new Font(UiFamily, 9.5f, FontStyle.Regular);
        private static readonly Font FDoing = new Font(UiFamily, 11f, FontStyle.Bold);
        private static readonly Font FDone = new Font(UiFamily, 17f, FontStyle.Bold);
        private static readonly Font FButton = new Font(UiFamily, 9.5f, FontStyle.Regular);

        private Panel _pageWelcome, _pageProgress, _pageDone;
        private TextBox _tbDir;
        private Button _btnBrowse, _btnInstall, _btnCancel, _btnFinish;
        private CheckBox _cbDesktop, _cbStartMenu, _cbLaunch;
        private Label _lblDoing, _lblPct, _lblDoneDetail, _lblDoneTitle;
        private Panel _barOuter, _barInner;

        private bool _busy;
        private string _dir = SetupOptions.DefaultInstallDir;
        private InstallOutcome _outcome;

        public SetupForm(SetupOptions opt)
        {
            _dir = opt.Dir;
            Text = Title;
            Font = FBody;
            BackColor = Color.White;
            ForeColor = TextMain;
            ClientSize = new Size(540, 380);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = LoadAppIcon(); } catch { }

            BuildHeader();
            BuildBody();

            FormClosing += OnFormClosing;
            Shown += delegate
            {
                if (opt.NoShortcuts)
                {
                    _cbDesktop.Checked = false;
                    _cbStartMenu.Checked = false;
                }
                if (opt.NoLaunch) _cbLaunch.Checked = false;
                _tbDir.Text = _dir;
                _tbDir.Focus();
                _tbDir.SelectAll();
            };
        }

        private static string PickFamily(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    using (FontFamily ff = new FontFamily(names[i])) { return ff.Name; }
                }
                catch { }
            }
            return SystemFonts.MessageBoxFont.FontFamily.Name;
        }

        private static Icon LoadAppIcon()
        {
            using (Stream s = typeof(SetupForm).Assembly.GetManifestResourceStream("app.ico"))
            {
                if (s != null) return new Icon(s);
            }
            return SystemIcons.Application;
        }

        private static Bitmap LoadLogoBitmap(int size)
        {
            try
            {
                using (Stream s = typeof(SetupForm).Assembly.GetManifestResourceStream("app.ico"))
                {
                    if (s != null)
                    {
                        using (Icon ic = new Icon(s, new Size(size, size)))
                        {
                            return ic.ToBitmap();
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        // ---------------- 头部 ----------------
        private void BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 88;
            header.BackColor = HeaderBg;

            PictureBox logo = new PictureBox();
            logo.Location = new Point(24, 15);
            logo.Size = new Size(56, 56);
            logo.BackColor = HeaderBg;
            logo.SizeMode = PictureBoxSizeMode.CenterImage;
            Bitmap bmp = LoadLogoBitmap(56);
            if (bmp != null) logo.Image = bmp;
            header.Controls.Add(logo);

            Label t = new Label();
            t.AutoSize = true;
            t.Text = "BrzClevoFanControl";
            t.Font = FHeaderTitle;
            t.ForeColor = Color.White;
            t.BackColor = HeaderBg;
            t.Location = new Point(96, 15);
            header.Controls.Add(t);

            Label sub = new Label();
            sub.AutoSize = true;
            sub.Text = "Clevo EC 风扇控制 · 安装程序";
            sub.Font = FHeaderSub;
            sub.ForeColor = HeaderSub;
            sub.BackColor = HeaderBg;
            sub.Location = new Point(98, 52);
            header.Controls.Add(sub);

            Label ver = new Label();
            ver.Text = "版本 1.8.2";
            ver.Font = FSmall;
            ver.ForeColor = HeaderVer;
            ver.BackColor = HeaderBg;
            ver.TextAlign = ContentAlignment.MiddleRight;
            ver.AutoSize = false;
            ver.Size = new Size(110, 20);
            ver.Location = new Point(406, 16);
            header.Controls.Add(ver);

            Panel line = new Panel();
            line.Dock = DockStyle.Bottom;
            line.Height = 3;
            line.BackColor = HeaderLine;
            header.Controls.Add(line);

            Controls.Add(header);
        }

        // ---------------- 主体 ----------------
        private void BuildBody()
        {
            Panel body = new Panel();
            body.Location = new Point(0, 91);
            body.Size = new Size(540, 289);
            body.BackColor = Color.White;
            Controls.Add(body);

            _pageWelcome = BuildWelcomePage();
            _pageProgress = BuildProgressPage();
            _pageDone = BuildDonePage();
            body.Controls.Add(_pageWelcome);
            body.Controls.Add(_pageProgress);
            body.Controls.Add(_pageDone);
            _pageProgress.Visible = false;
            _pageDone.Visible = false;
        }

        private Panel BuildWelcomePage()
        {
            Panel page = new Panel();
            page.Location = new Point(0, 0);
            page.Size = new Size(540, 289);
            page.BackColor = Color.White;

            Label lblDir = new Label();
            lblDir.AutoSize = true;
            lblDir.Text = "安装目录";
            lblDir.Font = FBody;
            lblDir.ForeColor = Color.FromArgb(0x37, 0x41, 0x51);
            lblDir.Location = new Point(30, 20);
            page.Controls.Add(lblDir);

            _tbDir = new TextBox();
            _tbDir.Location = new Point(30, 44);
            _tbDir.Size = new Size(396, 26);
            _tbDir.AutoSize = false;
            _tbDir.Font = FInput;
            _tbDir.BorderStyle = BorderStyle.FixedSingle;
            _tbDir.Text = _dir;
            page.Controls.Add(_tbDir);

            _btnBrowse = MakeSecondaryButton("浏览…");
            _btnBrowse.Location = new Point(434, 43);
            _btnBrowse.Size = new Size(78, 28);
            _btnBrowse.Click += delegate
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选择 BrzClevoFanControl 的安装目录";
                    dlg.ShowNewFolderButton = true;
                    string cur = _tbDir.Text.Trim();
                    if (cur.Length > 0 && Directory.Exists(cur)) dlg.SelectedPath = cur;
                    if (dlg.ShowDialog(this) == DialogResult.OK) _tbDir.Text = dlg.SelectedPath;
                }
            };
            page.Controls.Add(_btnBrowse);

            _cbDesktop = MakeCheck("创建桌面快捷方式", new Point(30, 88));
            _cbStartMenu = MakeCheck("创建开始菜单快捷方式", new Point(30, 116));
            _cbLaunch = MakeCheck("安装完成后启动 BrzClevoFanControl", new Point(30, 144));
            page.Controls.Add(_cbDesktop);
            page.Controls.Add(_cbStartMenu);
            page.Controls.Add(_cbLaunch);

            Label note = new Label();
            note.AutoSize = false;
            note.Location = new Point(30, 186);
            note.Size = new Size(480, 36);
            note.Text = "已内置 EC 驱动，如系统未安装 zntport 驱动服务将自动引导安装。";
            note.Font = FSmall;
            note.ForeColor = TextSub;
            page.Controls.Add(note);

            _btnCancel = MakeSecondaryButton("取消");
            _btnCancel.Location = new Point(324, 234);
            _btnCancel.Size = new Size(88, 32);
            _btnCancel.Click += delegate { Close(); };
            page.Controls.Add(_btnCancel);

            _btnInstall = MakePrimaryButton("安装");
            _btnInstall.Location = new Point(420, 234);
            _btnInstall.Size = new Size(88, 32);
            _btnInstall.Click += OnInstallClick;
            page.Controls.Add(_btnInstall);

            return page;
        }

        private Panel BuildProgressPage()
        {
            Panel page = new Panel();
            page.Location = new Point(0, 0);
            page.Size = new Size(540, 289);
            page.BackColor = Color.White;

            _lblDoing = new Label();
            _lblDoing.AutoSize = false;
            _lblDoing.Location = new Point(30, 76);
            _lblDoing.Size = new Size(480, 24);
            _lblDoing.Text = "正在准备安装…";
            _lblDoing.Font = FDoing;
            _lblDoing.ForeColor = TextMain;
            page.Controls.Add(_lblDoing);

            _barOuter = new Panel();
            _barOuter.Location = new Point(30, 112);
            _barOuter.Size = new Size(480, 10);
            _barOuter.BackColor = BarBg;
            page.Controls.Add(_barOuter);

            _barInner = new Panel();
            _barInner.Location = new Point(0, 0);
            _barInner.Size = new Size(0, 10);
            _barInner.BackColor = Primary;
            _barOuter.Controls.Add(_barInner);

            _lblPct = new Label();
            _lblPct.AutoSize = true;
            _lblPct.Text = "0%";
            _lblPct.Font = FSmall;
            _lblPct.ForeColor = TextSub;
            _lblPct.Location = new Point(30, 130);
            page.Controls.Add(_lblPct);

            Label hint = new Label();
            hint.AutoSize = false;
            hint.Location = new Point(30, 236);
            hint.Size = new Size(480, 20);
            hint.Text = "安装过程中请不要关闭此窗口。";
            hint.Font = FSmall;
            hint.ForeColor = TextSub;
            page.Controls.Add(hint);

            return page;
        }

        private Panel BuildDonePage()
        {
            Panel page = new Panel();
            page.Location = new Point(0, 0);
            page.Size = new Size(540, 289);
            page.BackColor = Color.White;

            _lblDoneTitle = new Label();
            _lblDoneTitle.AutoSize = true;
            _lblDoneTitle.Location = new Point(30, 22);
            _lblDoneTitle.Text = "✓ 安装完成";
            _lblDoneTitle.Font = FDone;
            _lblDoneTitle.ForeColor = HeaderBg;
            page.Controls.Add(_lblDoneTitle);

            _lblDoneDetail = new Label();
            _lblDoneDetail.AutoSize = false;
            _lblDoneDetail.Location = new Point(30, 68);
            _lblDoneDetail.Size = new Size(480, 156);
            _lblDoneDetail.Font = FBody;
            _lblDoneDetail.ForeColor = Color.FromArgb(0x37, 0x41, 0x51);
            page.Controls.Add(_lblDoneDetail);

            _btnFinish = MakePrimaryButton("完成");
            _btnFinish.Location = new Point(420, 234);
            _btnFinish.Size = new Size(88, 32);
            _btnFinish.Click += delegate
            {
                LastExitCode = 0;
                Close();
            };
            page.Controls.Add(_btnFinish);

            return page;
        }

        // ---------------- 控件工厂 ----------------
        private static Button MakePrimaryButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = FButton;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Primary;
            b.ForeColor = Color.White;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = PrimaryHover;
            b.FlatAppearance.MouseDownBackColor = PrimaryHover;
            b.TabStop = true;
            b.Cursor = Cursors.Hand;
            b.Margin = new Padding(0);
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private static Button MakeSecondaryButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = FButton;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.White;
            b.ForeColor = Color.FromArgb(0x37, 0x41, 0x51);
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = BorderCol;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(0xF1, 0xF5, 0xF9);
            b.TabStop = true;
            b.Cursor = Cursors.Hand;
            b.Margin = new Padding(0);
            b.UseVisualStyleBackColor = false;
            return b;
        }

        private static CheckBox MakeCheck(string text, Point loc)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Font = FBody;
            c.ForeColor = TextMain;
            c.BackColor = Color.White;
            c.Location = loc;
            c.Checked = true;
            return c;
        }

        private void SetProgress(int pct)
        {
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            int w = (int)Math.Round(_barOuter.Width * (pct / 100.0));
            _barInner.Width = w;
            _lblPct.Text = pct + "%";
        }

        // ---------------- 交互 ----------------
        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            if (_busy) return;
            string raw = _tbDir.Text.Trim().Trim('"');
            if (raw.Length == 0)
            {
                MessageBox.Show(this, "请填写安装目录。", Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string dir;
            try
            {
                if (!Path.IsPathRooted(raw)) raw = Path.GetFullPath(raw);
                dir = Path.GetFullPath(raw);
            }
            catch
            {
                MessageBox.Show(this, "安装目录路径无效，请重新选择。", Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (dir.Length <= 3 && dir.EndsWith("\\"))
            {
                dir = dir.TrimEnd('\\') + "\\BrzClevoFanControl";
            }
            _dir = dir;

            // 快速预检：主程序在跑就直接拦下（引擎里还会再查一次）
            if (InstallEngine.IsMainRunning())
            {
                MessageBox.Show(this, "检测到 BrzClevoFanControl 正在运行，请先从系统托盘右键退出程序后再安装。",
                    Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _busy = true;
            _btnInstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _btnCancel.Enabled = false;
            _pageWelcome.Visible = false;
            _pageDone.Visible = false;
            _pageProgress.Visible = true;
            _lblDoing.Text = "正在准备安装…";
            SetProgress(0);

            SetupLog.Init("gui");
            SetupLog.Info("GUI 安装: dir=" + dir + " 桌面快捷方式=" + _cbDesktop.Checked
                + " 开始菜单=" + _cbStartMenu.Checked + " 完成后启动=" + _cbLaunch.Checked);

            InstallContext ctx = new InstallContext();
            ctx.Dir = dir;
            ctx.DesktopShortcut = _cbDesktop.Checked;
            ctx.StartMenuShortcut = _cbStartMenu.Checked;
            ctx.Launch = _cbLaunch.Checked;
            ctx.Driver = true;
            ctx.Progress = delegate(int p, string t)
            {
                try
                {
                    if (IsHandleCreated && !IsDisposed)
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (IsDisposed) return;
                            SetProgress(p);
                            _lblDoing.Text = t;
                        });
                    }
                }
                catch { }
            };

            Thread th = new Thread(delegate ()
            {
                InstallOutcome outcome;
                try { outcome = InstallEngine.Install(ctx); }
                catch (Exception ex)
                {
                    SetupLog.Error("安装异常: " + ex);
                    outcome = new InstallOutcome();
                    outcome.ExitCode = 3;
                    outcome.Message = "安装过程出现异常：" + ex.Message;
                }
                try
                {
                    if (IsHandleCreated && !IsDisposed)
                    {
                        BeginInvoke((Action)delegate { OnInstallFinished(outcome); });
                    }
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void OnInstallFinished(InstallOutcome outcome)
        {
            _busy = false;
            _outcome = outcome;
            _btnBrowse.Enabled = true;
            _btnCancel.Enabled = true;
            _btnInstall.Enabled = true;

            if (outcome.ExitCode == 2)
            {
                _pageProgress.Visible = false;
                _pageWelcome.Visible = true;
                MessageBox.Show(this, outcome.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (outcome.ExitCode != 0)
            {
                _pageProgress.Visible = false;
                _pageWelcome.Visible = true;
                MessageBox.Show(this, "安装失败：\r\n\r\n" + outcome.Message
                    + "\r\n\r\n详细日志：%TEMP%\\BrzClevoFanControl_Setup.log", Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("BrzClevoFanControl 已成功安装到：");
            sb.AppendLine(_dir);
            sb.AppendLine();
            sb.AppendLine("· 主程序与看门狗：BrzClevoFanControl.exe（1.8.2）、EcWatchDog.exe");
            sb.AppendLine("· 默认配置：AppSettings.ini、EcCurves.ini（已有配置未被覆盖）");
            sb.AppendLine("· 驱动包：" + Path.Combine(_dir, InstallEngine.DriverFolderName) + "（原厂 NTPort 驱动 7 件）");
            if (outcome.DesktopShortcut.Length > 0) sb.AppendLine("· 桌面快捷方式：已创建");
            if (outcome.StartMenuShortcut.Length > 0) sb.AppendLine("· 开始菜单快捷方式：已创建");
            if (!outcome.DriverOk && outcome.DriverNote.Length > 0) sb.AppendLine("· 注意：" + outcome.DriverNote);
            foreach (string w in outcome.Warnings) sb.AppendLine("· " + w);
            sb.AppendLine();
            sb.AppendLine("卸载：退出程序后删除安装目录，并删除桌面 / 开始菜单快捷方式即可。");

            _lblDoneDetail.Text = sb.ToString();
            _pageProgress.Visible = false;
            _pageDone.Visible = true;
            _btnFinish.Focus();
        }
    }
}
