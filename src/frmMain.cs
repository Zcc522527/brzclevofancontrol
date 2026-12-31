using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MyEcFanCtrl
{
    public class frmMain : Form
    {
        // ============ 常量 ============
        private const string AppTitle = "BrzClevoFanControl";
        private const string LegendFull = "● CPU 温度   ● GPU 温度";
        private const string LegendShort = "● CPU   ● GPU";
        private const int ContentMaxWidth = 1180;   // 最大化时内容区最大宽，居中
        private const string WdtProcName = "EcWatchDog";
        private const string WdtExeName = "EcWatchDog.exe";
        private const int ControlIntervalMs = 500;   // 写 EC 的控制周期，恒定不变（B6）
        private const int TimerTickMs = 100;
        private const int RpmIntervalTicks = 20;     // 转速刷新 20×100ms = 2000ms（RPM 读取在原生 DLL 里忙等，贵）
        private const int EmergencySeconds = 60;

        private static readonly Mutex Mux = new Mutex();
        private static ClevoEcInfo _recoverEc;

        // ============ EC ============
        private ClevoEcInfo _ec;
        private bool _ecReady;
        private string _ecErr = "";
        private int _fanCount = 0;
        private string _ecVersion = "";

        // ============ 配置 ============
        private SettingsStore _cfg;
        private FanMode _startPreset = FanMode.Balanced;

        // ============ 运行态 ============
        private FanMode _mode = FanMode.Balanced;
        private bool _enterModePending = true;
        private ushort[] _cpuT = null, _cpuP = null, _gpuT = null, _gpuP = null;
        private int _tick;
        private int _lastUiTick = -100;
        private int _lastControlTick = -100;
        private int _lastRpmTick = -1000;   // 上一次读 RPM 的 tick（节流 2s 用）
        private int _rpmIntervalTicks = RpmIntervalTicks;   // 自适应间隔：EC 忙（读得慢）时翻倍，最快回到 2s
        private int _rpmFastCnt;
        private readonly System.Diagnostics.Stopwatch _rpmSw = new System.Diagnostics.Stopwatch();
        private int _writeCacheCpu = -1, _writeCacheGpu = -1;
        private long _lastForceCpuMs = -1, _lastForceGpuMs = -1;   // 1.8.1：该风扇上次写 EC 的时间戳（每 5s 强制重写用）
        private int _autoMaxCntCpu, _autoMaxCntGpu;
        private bool _autoHoldCpu, _autoHoldGpu;
        // 1.8.2 温度跳变确认器（每路一个）：替代 1.8.1 的 _seen/_lowCnt/_ignCnt/_lastValid 四个散变量
        private readonly TempSpikeGuard _cpuGuard = new TempSpikeGuard();
        private readonly TempSpikeGuard _gpuGuard = new TempSpikeGuard();
        private int _lastGoodTickCpu = -100000, _lastGoodTickGpu = -100000;   // 1.8.2：最后一次读到有效温度的 _tick
        private const int StaleTempTicks = 2 * (ControlIntervalMs / TimerTickMs);   // 2 个控制步 ≈ 1s
        private int _cpuTemp = -1, _gpuTemp = -1, _cpuPct, _gpuPct, _cpuRpm = -1, _gpuRpm = -1;   // 转速 -1 = 尚无有效读数（显示 —）
        private int _cpuTempEff = -1, _gpuTempEff = -1;                    // 每控制周期算一次的生效温度（含毛刺保护）
        // 1.8.1 占空比平滑器（每路一个）+ 实际写 EC 的最后一档输出（界面"目标"显示用）
        private FanSmoother _cpuSmooth, _gpuSmooth;
        private int _cpuOut = FanSmoother.MinDuty, _gpuOut = FanSmoother.MinDuty;
        private readonly System.Diagnostics.Stopwatch _ctlSw = new System.Diagnostics.Stopwatch();
        private long _lastCtlMs = -1;                                      // 上一控制步的耗时戳（算实际 dt）
        private DateTime _emergencyUntil = DateTime.MinValue;   // 墙钟截止（不用 Timer tick 计数，避免 Timer 抖动把 60s 拖成 90s）
        private FanMode _emergencyPrev = FanMode.Balanced;
        private bool _wdtRunning;
        private int _wdtCheckTick = -100;
        private bool _exiting;
        private bool _firstHideHintShown = true;
        private bool _trayHintShown;
        private string _lastTrayText = "";

        // ============ UI ============
        private TabStrip _mainTabs;
        private Panel _pageHost, _pageMonitor, _pageSettings;
        private MetricCard _cardCpu, _cardGpu;
        private SegmentBar _segMode;
        private Label _lblEmergency;
        private ECChartPanel _chart;
        private Label _lbLegend;
        private Button _btnPause, _btnClearChart;

        private TabStrip _setTabs;
        private Panel _setHost;
        private Panel _paneCommon, _paneAdv, _paneAbout;
        private Panel _footPanel;
        private Button _btnSave;

        private CheckBox _cbAutoStart, _cbStartMin, _cbEnaWdt, _cbIgnAbn, _cbOnlyVisible, _cbPlotOnChange;
        private Label _lbAutoStartHint, _lbWdtState, _lbIgnWarn, _lbCurveErr, _lbCurvesHint;
        private SegmentBar _segStartMode;
        private ComboBox _cbLogout, _cbRefresh;
        private NumericUpDown _nudLogoutFix;
        private NumericUpDown[] _nudCpuT = new NumericUpDown[PresetCurves.PointCount];
        private NumericUpDown[] _nudCpuP = new NumericUpDown[PresetCurves.PointCount];
        private NumericUpDown[] _nudGpuT = new NumericUpDown[PresetCurves.PointCount];
        private NumericUpDown[] _nudGpuP = new NumericUpDown[PresetCurves.PointCount];
        private CurveSpark _spark;
        private Button _btnMax, _btnApplyCurves, _btnResetCurves, _btnRetryEc, _btnInstallDriver;
        private Panel _ecErrCard;
        private Label _lbAboutVer;
        private StatusBar _status;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolTip _tip;
        private System.Windows.Forms.Timer _timer;

        private bool _curvesEdited;
        private bool _loadingUi;

        public frmMain()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _cfg = new SettingsStore(baseDir);
            _cfg.Load();
            _startPreset = _cfg.StartPreset;

            Text = AppTitle;
            Icon = LoadAppIcon();
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            BackColor = Theme.Canvas;
            ForeColor = Theme.TextPrimary;
            Font = Theme.Body;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 620);
            MinimumSize = new Size(480, 560);
            KeyPreview = false;

            ApplyConfigToRuntime();
            BuildUi();
            ApplySavedBounds();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = TimerTickMs;
            _timer.Tick += OnTimerTick;
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream s = typeof(frmMain).Assembly.GetManifestResourceStream("app.ico"))
                {
                    if (s != null) return new Icon(s);
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        private void ApplyConfigToRuntime()
        {
            _mode = (_cfg.StartPreset == FanMode.Custom) ? FanMode.Custom : _cfg.StartPreset;
            if (_mode == FanMode.Max) _mode = FanMode.Balanced;
            LoadActiveCurves();
            // 1.8.1：平滑器按当前曲线求值（闭包读 _cpuT/_cpuP/_gpuT/_gpuP，切换模式后自动跟新曲线）
            _cpuSmooth = new FanSmoother(delegate(int t) { return PresetCurves.Duty(_cpuT, _cpuP, t); });
            _gpuSmooth = new FanSmoother(delegate(int t) { return PresetCurves.Duty(_gpuT, _gpuP, t); });
            _cpuOut = _cpuSmooth.Output;
            _gpuOut = _gpuSmooth.Output;
        }

        private void LoadActiveCurves()
        {
            if (_mode == FanMode.Custom)
            {
                _cpuT = _cfg.CpuT; _cpuP = _cfg.CpuP; _gpuT = _cfg.GpuT; _gpuP = _cfg.GpuP;
            }
            else
            {
                ushort[] t, p;
                PresetCurves.Get(_mode, out t, out p);
                _cpuT = t; _cpuP = p; _gpuT = PresetCurves.Clone(t); _gpuP = PresetCurves.Clone(p);
            }
        }

        private void ApplySavedBounds()
        {
            if (_cfg.WinW >= 480 && _cfg.WinH >= 560)
            {
                Rectangle scr = Screen.PrimaryScreen.WorkingArea;
                int w = Math.Min(_cfg.WinW, scr.Width);
                int h = Math.Min(_cfg.WinH, scr.Height);
                int x = _cfg.WinX == int.MinValue ? scr.Left + (scr.Width - w) / 2 : _cfg.WinX;
                int y = _cfg.WinY == int.MinValue ? scr.Top + (scr.Height - h) / 2 : _cfg.WinY;
                if (x < scr.Left - w + 80 || x > scr.Right - 80 || y < scr.Top - 10 || y > scr.Bottom - 60)
                {
                    x = scr.Left + (scr.Width - w) / 2;
                    y = scr.Top + (scr.Height - h) / 2;
                }
                StartPosition = FormStartPosition.Manual;
                Bounds = new Rectangle(x, y, w, h);
            }
        }

        // ============================================================ UI 构建
        private void BuildUi()
        {
            _mainTabs = new TabStrip();
            _mainTabs.Dock = DockStyle.Fill;
            _mainTabs.Items = new string[] { "监控", "设置" };
            _mainTabs.SelectedIndex = 0;
            _mainTabs.SelectedIndexChanged += delegate { SwitchMainTab(); };

            _pageHost = new Panel();
            _pageHost.Dock = DockStyle.Fill;
            _pageHost.BackColor = Theme.Canvas;

            _pageMonitor = new Panel();
            _pageMonitor.Dock = DockStyle.Fill;
            _pageMonitor.BackColor = Theme.Canvas;
            _pageMonitor.Padding = new Padding(Theme.Sp16);
            BuildMonitorPage();

            _pageSettings = new Panel();
            _pageSettings.Dock = DockStyle.Fill;
            _pageSettings.BackColor = Theme.Canvas;
            _pageSettings.Padding = new Padding(Theme.Sp16);
            BuildSettingsPage();
            _pageSettings.Visible = false;

            _pageHost.Controls.Add(_pageMonitor);
            _pageHost.Controls.Add(_pageSettings);

            _status = new StatusBar();
            _status.Dock = DockStyle.Fill;
            _status.ActionClicked += OnStatusAction;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.BackColor = Theme.Canvas;
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            root.Controls.Add(_mainTabs, 0, 0);
            root.Controls.Add(_pageHost, 0, 1);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);

            BuildTray();
        }

        private void BuildMonitorPage()
        {
            TableLayoutPanel lay = new TableLayoutPanel();
            lay.Dock = DockStyle.Fill;
            lay.ColumnCount = 1;
            lay.RowCount = 4;
            lay.BackColor = Theme.Canvas;
            lay.Margin = new Padding(0);
            lay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            lay.RowStyles.Add(new RowStyle(SizeType.Absolute, 132F));
            lay.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            lay.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            lay.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            TableLayoutPanel cards = new TableLayoutPanel();
            cards.Dock = DockStyle.Fill;
            cards.ColumnCount = 2;
            cards.RowCount = 1;
            cards.BackColor = Theme.Canvas;
            cards.Margin = new Padding(0);
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _cardCpu = new MetricCard();
            _cardCpu.Dock = DockStyle.Fill;
            _cardCpu.Margin = new Padding(0, 0, 6, 0);
            _cardCpu.Title = "CPU";
            _cardCpu.RpmLinkClicked += delegate { EnableRpmDisplay(); };
            _cardGpu = new MetricCard();
            _cardGpu.Dock = DockStyle.Fill;
            _cardGpu.Margin = new Padding(6, 0, 0, 0);
            _cardGpu.Title = "GPU";
            _cardGpu.RpmLinkClicked += delegate { EnableRpmDisplay(); };
            cards.Controls.Add(_cardCpu, 0, 0);
            cards.Controls.Add(_cardGpu, 1, 0);

            _segMode = new SegmentBar();
            _segMode.Dock = DockStyle.Fill;
            _segMode.Margin = new Padding(0, 0, 0, 12);
            _segMode.Items = new string[] { "静音", "均衡", "性能", "自定义", "自动" };
            _segMode.SelectedIndexChanged += OnModeSegmentChanged;

            _lblEmergency = new Label();
            _lblEmergency.Dock = DockStyle.Fill;
            _lblEmergency.AutoSize = true;
            _lblEmergency.Font = Theme.Caption;
            _lblEmergency.ForeColor = Theme.Accent;
            _lblEmergency.Cursor = Cursors.Hand;
            _lblEmergency.Text = "已启用应急满转 · 点此恢复正常";
            _lblEmergency.Visible = false;
            _lblEmergency.Click += delegate { RestoreEmergency(); };

            CardPanel chartCard = new CardPanel();
            chartCard.Dock = DockStyle.Fill;
            chartCard.Margin = new Padding(0);
            chartCard.Padding = new Padding(1);

            TableLayoutPanel chartLay = new TableLayoutPanel();
            chartLay.Dock = DockStyle.Fill;
            chartLay.ColumnCount = 1;
            chartLay.RowCount = 2;
            chartLay.BackColor = Theme.Surface;
            chartLay.Margin = new Padding(0);
            chartLay.Padding = new Padding(12, 8, 12, 12);
            chartLay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            chartLay.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            chartLay.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel head = new Panel();
            head.Dock = DockStyle.Fill;
            head.BackColor = Theme.Surface;
            Label lt = new Label();
            lt.Text = "温度与风扇曲线";
            lt.Font = Theme.H2;
            lt.ForeColor = Theme.TextPrimary;
            lt.AutoSize = true;
            lt.Location = new Point(0, 6);
            head.Controls.Add(lt);
            Label lg = new Label();
            lg.Text = LegendFull;
            lg.Font = Theme.Caption;
            lg.ForeColor = Theme.TextTertiary;
            lg.AutoSize = false;
            lg.AutoEllipsis = true;
            lg.TextAlign = ContentAlignment.MiddleLeft;
            lg.BackColor = Theme.Surface;
            head.Controls.Add(lg);
            _lbLegend = lg;

            _btnPause = new Button();
            _btnPause.Text = "暂停刷新";
            Theme.StyleSecondary(_btnPause);
            _btnPause.Size = new Size(88, 28);
            _btnPause.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnPause.Click += delegate
            {
                _chart.Paused = !_chart.Paused;
                _btnPause.Text = _chart.Paused ? "继续刷新" : "暂停刷新";
            };
            head.Controls.Add(_btnPause);

            _btnClearChart = new Button();
            _btnClearChart.Text = "清空";
            Theme.StyleSecondary(_btnClearChart);
            _btnClearChart.Size = new Size(64, 28);
            _btnClearChart.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClearChart.Click += delegate { _chart.Clear(); };
            head.Controls.Add(_btnClearChart);

            head.Resize += delegate
            {
                int x = head.Width;
                _btnClearChart.Location = new Point(x - _btnClearChart.Width, 4);
                x -= _btnClearChart.Width + 8;
                _btnPause.Location = new Point(x - _btnPause.Width, 4);
                x -= _btnPause.Width + 10;
                // 图例夹在标题与按钮之间：宽时「● CPU 温度 ● GPU 温度」，窗口窄（480）自动降级为「● CPU ● GPU」，再不够才省略号
                int lgLeft = lt.Right + 10;
                int avail = Math.Max(0, x - lgLeft);
                string want = avail >= 150 ? LegendFull : (avail >= 96 ? LegendShort : LegendFull);
                if (lg.Text != want) lg.Text = want;
                lg.Bounds = new Rectangle(lgLeft, 11, avail, 20);
                lt.Location = new Point(0, 9);
            };

            _chart = new ECChartPanel();
            _chart.Dock = DockStyle.Fill;
            _chart.SampleIntervalMs = ControlIntervalMs;

            chartLay.Controls.Add(head, 0, 0);
            chartLay.Controls.Add(_chart, 0, 1);
            chartCard.Controls.Add(chartLay);

            lay.Controls.Add(cards, 0, 0);
            lay.Controls.Add(_segMode, 0, 1);
            lay.Controls.Add(_lblEmergency, 0, 2);
            lay.Controls.Add(chartCard, 0, 3);
            _pageMonitor.Controls.Add(lay);
            CenterHosted(lay, _pageMonitor);

            // EC 未就绪提示卡（盖住内容区）
            _ecErrCard = new Panel();
            _ecErrCard.Dock = DockStyle.Fill;
            _ecErrCard.BackColor = Theme.RedBg;
            _ecErrCard.Visible = false;
            _ecErrCard.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Theme.Red600, 1f))
                {
                    pe.Graphics.DrawRectangle(p, 0, 0, _ecErrCard.Width - 1, _ecErrCard.Height - 1);
                }
            };
            Label ecT = new Label();
            ecT.Text = "未能读取 EC 数据";
            ecT.Font = Theme.H2;
            ecT.ForeColor = Theme.Red600;
            ecT.AutoSize = true;
            ecT.Location = new Point(20, 20);
            _ecErrCard.Controls.Add(ecT);
            Label ecB = new Label();
            ecB.Text = "未检测到 EC 驱动或驱动服务未运行。可点击「安装内置驱动」按提示安装后重试。";
            ecB.Font = Theme.Body;
            ecB.ForeColor = Theme.TextPrimary;
            ecB.Location = new Point(20, 54);
            ecB.Size = new Size(420, 44);
            _ecErrCard.Controls.Add(ecB);
            Label ecCode = new Label();
            ecCode.Name = "ecCode";
            ecCode.Text = "";
            ecCode.Font = Theme.Caption;
            ecCode.ForeColor = Theme.TextTertiary;
            ecCode.Location = new Point(20, 104);
            ecCode.Size = new Size(420, 24);
            _ecErrCard.Controls.Add(ecCode);
            _btnRetryEc = new Button();
            _btnRetryEc.Text = "重试";
            Theme.StyleSecondary(_btnRetryEc);
            _btnRetryEc.Location = new Point(20, 140);
            _btnRetryEc.Size = new Size(72, 30);
            _btnRetryEc.Click += delegate { InitEc(); };
            _ecErrCard.Controls.Add(_btnRetryEc);
            _btnInstallDriver = new Button();
            _btnInstallDriver.Text = "安装内置驱动";
            Theme.StyleSecondary(_btnInstallDriver);
            _btnInstallDriver.Location = new Point(100, 140);
            _btnInstallDriver.Size = new Size(120, 30);
            _btnInstallDriver.Click += OnInstallDriverClick;
            _ecErrCard.Controls.Add(_btnInstallDriver);
            _pageMonitor.Controls.Add(_ecErrCard);
        }

        private void BuildSettingsPage()
        {
            TableLayoutPanel lay = new TableLayoutPanel();
            lay.Dock = DockStyle.Fill;
            lay.ColumnCount = 1;
            lay.RowCount = 3;
            lay.BackColor = Theme.Canvas;
            lay.Margin = new Padding(0);
            lay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            lay.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            lay.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            lay.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));

            _setTabs = new TabStrip();
            _setTabs.Dock = DockStyle.Fill;
            _setTabs.Items = new string[] { "常用", "高级", "关于" };
            _setTabs.SelectedIndex = 0;
            _setTabs.SelectedIndexChanged += delegate { SwitchSetTab(); };

            _setHost = new Panel();
            _setHost.Dock = DockStyle.Fill;
            _setHost.BackColor = Theme.Canvas;
            _setHost.Padding = new Padding(0, 12, 0, 0);

            _paneCommon = NewPane();
            _paneAdv = NewPane();
            _paneAbout = NewPane();
            BuildCommonPane();
            BuildAdvPane();
            BuildAboutPane();
            _paneAdv.Visible = false;
            _paneAbout.Visible = false;
            _setHost.Controls.Add(_paneCommon);
            _setHost.Controls.Add(_paneAdv);
            _setHost.Controls.Add(_paneAbout);

            Panel foot = new Panel();
            foot.Dock = DockStyle.Fill;
            foot.BackColor = Theme.Canvas;
            _footPanel = foot;
            _btnSave = new Button();
            _btnSave.Text = "保存设置";
            Theme.StylePrimary(_btnSave);
            _btnSave.Size = new Size(104, 32);
            _btnSave.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSave.Click += OnSaveClick;
            foot.Controls.Add(_btnSave);
            foot.Resize += delegate { _btnSave.Location = new Point(foot.Width - _btnSave.Width, 6); };

            lay.Controls.Add(_setTabs, 0, 0);
            lay.Controls.Add(_setHost, 0, 1);
            lay.Controls.Add(foot, 0, 2);
            _pageSettings.Controls.Add(lay);
            CenterHosted(lay, _pageSettings);
        }

        private static Panel NewPane()
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.AutoScroll = true;
            p.BackColor = Theme.Canvas;
            return p;
        }

        private static TableLayoutPanel NewStack()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 1;
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.BackColor = Theme.Canvas;
            t.Margin = new Padding(0);
            t.Padding = new Padding(0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            return t;
        }

        private static void AddBlock(TableLayoutPanel stack, Control c)
        {
            int row = stack.RowCount;
            stack.RowCount = row + 1;
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            c.Margin = new Padding(0);
            stack.Controls.Add(c, 0, row);
        }

        private static TableLayoutPanel NewForm()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 2;
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.BackColor = Theme.Surface;
            t.Margin = new Padding(0);
            t.Padding = new Padding(16, 8, 16, 8);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152F));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            return t;
        }

        private static FlowLayoutPanel AddRow(TableLayoutPanel form, string label, params Control[] controls)
        {
            int row = form.RowCount;
            if (row == 0) { form.RowCount = 1; form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F)); }
            form.RowCount = row + 1;
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            Label l = new Label();
            l.Text = label;
            l.Font = Theme.Body;
            l.ForeColor = Theme.TextPrimary;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(0, 0, 8, 0);
            FlowLayoutPanel fl = new FlowLayoutPanel();
            fl.Dock = DockStyle.Fill;
            fl.FlowDirection = FlowDirection.LeftToRight;
            fl.WrapContents = false;
            fl.BackColor = Theme.Surface;
            fl.Margin = new Padding(0);
            fl.Padding = new Padding(0, 6, 0, 0);
            for (int i = 0; i < controls.Length; i++)
            {
                Control c = controls[i];
                c.Margin = new Padding(0, 0, 8, 0);
                fl.Controls.Add(c);
            }
            form.Controls.Add(l, 0, row);
            form.Controls.Add(fl, 1, row);
            return fl;
        }

        private static TableLayoutPanel AddSection(TableLayoutPanel stack, string title)
        {
            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 44;
            head.BackColor = Theme.Canvas;
            Label l = new Label();
            l.Text = title;
            l.Font = Theme.H2;
            l.ForeColor = Theme.TextPrimary;
            l.AutoSize = true;
            l.Location = new Point(4, 16);
            head.Controls.Add(l);
            Panel line = new Panel();
            line.Height = 1;
            line.BackColor = Theme.BorderSubtle;
            line.Dock = DockStyle.Bottom;
            head.Controls.Add(line);
            AddBlock(stack, head);
            return stack;
        }

        private static Label NewLabel(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.AutoSize = true;
            l.BackColor = Theme.Canvas;
            return l;
        }

        private static Label NewHint(string text, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = Theme.Caption;
            l.ForeColor = color;
            l.AutoSize = true;
            l.BackColor = Theme.Surface;
            l.Margin = new Padding(0, 4, 0, 0);
            return l;
        }

        private static CheckBox NewCheck(string text)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.AutoSize = true;
            c.Font = Theme.Body;
            c.ForeColor = Theme.TextPrimary;
            c.BackColor = Theme.Surface;
            c.FlatStyle = FlatStyle.System;
            c.Margin = new Padding(0, 2, 8, 0);
            return c;
        }

        private static ComboBox NewCombo()
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = Theme.Body;
            c.BackColor = Theme.InputBg;
            c.ForeColor = Theme.TextPrimary;
            c.Width = 132;
            return c;
        }

        private NumericUpDown NewNud(int min, int max, int inc, int width)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = inc;
            n.DecimalPlaces = 0;
            n.TextAlign = HorizontalAlignment.Right;
            n.Font = Theme.Body;
            n.BackColor = Theme.InputBg;
            n.ForeColor = Theme.TextPrimary;
            n.BorderStyle = BorderStyle.FixedSingle;
            n.Width = width;
            return n;
        }

        private void BuildCommonPane()
        {
            TableLayoutPanel stack = NewStack();
            AddSection(stack, "启动与运行");

            TableLayoutPanel form = NewForm();
            _cbAutoStart = NewCheck("开机时自动启动");
            _lbAutoStartHint = NewHint("", Theme.TextWarning);
            _cbAutoStart.CheckedChanged += OnAutoStartChanged;
            AddRow(form, "开机自启", _cbAutoStart, _lbAutoStartHint);

            _cbStartMin = NewCheck("启动时最小化到托盘");
            AddRow(form, "启动行为", _cbStartMin);

            _cbEnaWdt = NewCheck("运行看守进程（看门狗）");
            _lbWdtState = NewHint("", Theme.TextTertiary);
            _cbEnaWdt.CheckedChanged += OnWdtCheckChanged;
            AddRow(form, "看门狗", _cbEnaWdt, _lbWdtState);

            _segStartMode = new SegmentBar();
            _segStartMode.Width = 320;
            _segStartMode.Height = 32;
            _segStartMode.BackColor = Theme.Surface;
            _segStartMode.Items = new string[] { "静音", "均衡", "性能", "自定义", "自动" };
            FlowLayoutPanel segFlow = AddRow(form, "默认模式", _segStartMode);
            segFlow.Resize += delegate
            {
                int w = Math.Max(150, Math.Min(320, segFlow.ClientSize.Width));
                if (_segStartMode.Width != w) _segStartMode.Width = w;
            };
            AddBlock(stack, form);

            AddBlock(stack, NewLabel("  默认模式 = 程序启动时使用的风扇模式（可在监控页随时切换）。", Theme.Caption, Theme.TextTertiary));
            _paneCommon.Controls.Add(stack);
        }

        private void BuildAdvPane()
        {
            TableLayoutPanel stack = NewStack();

            AddSection(stack, "关机与保护");
            TableLayoutPanel form = NewForm();
            _cbLogout = NewCombo();
            _cbLogout.Items.AddRange(new object[] { "自动", "最大", "自定义" });
            _cbLogout.Width = 120;
            _nudLogoutFix = NewNud(1, 100, 5, 64);
            _lbCurvesHint = NewHint("%", Theme.TextTertiary);
            _cbLogout.SelectedIndexChanged += delegate { _nudLogoutFix.Enabled = _cbLogout.SelectedIndex == 2; };
            AddRow(form, "关机或注销时设为", _cbLogout, _nudLogoutFix, _lbCurvesHint);

            _cbIgnAbn = NewCheck("忽略异常高温读数");
            AddRow(form, "忽略异常高温", _cbIgnAbn);
            _cbIgnAbn.CheckedChanged += delegate { _lbIgnWarn.Visible = _cbIgnAbn.Checked; };

            _btnMax = new Button();
            _btnMax.Text = "应急满转（Max）";
            _btnMax.Size = new Size(132, 32);
            _btnMax.FlatStyle = FlatStyle.Flat;
            _btnMax.FlatAppearance.BorderSize = 1;
            _btnMax.FlatAppearance.BorderColor = Theme.Red600;
            _btnMax.FlatAppearance.MouseOverBackColor = Theme.RedBg;
            _btnMax.FlatAppearance.MouseDownBackColor = Theme.RedBg;
            _btnMax.BackColor = Theme.Surface;
            _btnMax.ForeColor = Theme.Red600;
            _btnMax.Font = Theme.BodyBold;
            _btnMax.Cursor = Cursors.Hand;
            _btnMax.Click += OnEmergencyClick;
            AddRow(form, "应急满转", _btnMax, NewHint("风扇将满转，60 秒后自动恢复", Theme.TextTertiary));
            AddBlock(stack, form);

            _lbIgnWarn = NewLabel("  此选项未经验证，开启后风扇可能不响应真实高温。", Theme.Caption, Theme.TextDanger);
            _lbIgnWarn.Visible = false;
            AddBlock(stack, _lbIgnWarn);

            // ---------- 温度曲线 ----------
            AddSection(stack, "温度曲线（自定义）");
            TableLayoutPanel grid = new TableLayoutPanel();
            grid.Dock = DockStyle.Top;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.ColumnCount = 2;
            grid.BackColor = Theme.Surface;
            grid.Padding = new Padding(16, 8, 16, 8);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            grid.Controls.Add(NewCell(NewLabel("CPU", Theme.BodyBold, Theme.TextPrimary)), 0, 0);
            grid.Controls.Add(NewCell(NewLabel("GPU", Theme.BodyBold, Theme.TextPrimary)), 1, 0);
            for (int i = 0; i < PresetCurves.PointCount; i++)
            {
                grid.RowCount = grid.RowCount + 1;
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
                grid.Controls.Add(NewCell(BuildCurveRow(i, true)), 0, i + 1);
                grid.Controls.Add(NewCell(BuildCurveRow(i, false)), 1, i + 1);
            }
            AddBlock(stack, grid);

            // 预览 + 操作
            TableLayoutPanel prevRow = new TableLayoutPanel();
            prevRow.Dock = DockStyle.Top;
            prevRow.AutoSize = true;
            prevRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            prevRow.ColumnCount = 2;
            prevRow.BackColor = Theme.Surface;
            prevRow.Padding = new Padding(16, 8, 16, 8);
            prevRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            prevRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160F));
            prevRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Fill;
            btns.FlowDirection = FlowDirection.TopDown;
            btns.WrapContents = false;
            btns.BackColor = Theme.Surface;
            _btnApplyCurves = new Button();
            _btnApplyCurves.Text = "应用自定义曲线";
            Theme.StyleSecondary(_btnApplyCurves);
            _btnApplyCurves.Size = new Size(128, 30);
            _btnApplyCurves.Margin = new Padding(0, 0, 0, 8);
            _btnApplyCurves.Click += OnApplyCurvesClick;
            btns.Controls.Add(_btnApplyCurves);
            _btnResetCurves = new Button();
            _btnResetCurves.Text = "载入均衡默认";
            Theme.StyleSecondary(_btnResetCurves);
            _btnResetCurves.Size = new Size(128, 30);
            _btnResetCurves.Click += delegate { LoadCurveEditor(PresetCurves.BalancedT, PresetCurves.BalancedP); _curvesEdited = true; };
            btns.Controls.Add(_btnResetCurves);
            prevRow.Controls.Add(btns, 0, 0);

            _spark = new CurveSpark();
            _spark.Dock = DockStyle.Fill;
            _spark.Margin = new Padding(8, 0, 0, 0);
            prevRow.Controls.Add(_spark, 1, 0);
            AddBlock(stack, prevRow);

            _lbCurveErr = NewLabel("", Theme.Caption, Theme.TextDanger);
            _lbCurveErr.Visible = false;
            AddBlock(stack, _lbCurveErr);

            // ---------- 显示与性能 ----------
            AddSection(stack, "显示与性能");
            TableLayoutPanel form2 = NewForm();
            _cbRefresh = NewCombo();
            _cbRefresh.Items.AddRange(new object[] { "200 毫秒", "500 毫秒", "1000 毫秒" });
            _cbRefresh.Width = 132;
            AddRow(form2, "界面刷新间隔", _cbRefresh);
            _cbOnlyVisible = NewCheck("隐藏到托盘时不再刷新界面（风扇控制照常运行）");
            AddRow(form2, "仅在窗口可见时刷新", _cbOnlyVisible);
            _cbPlotOnChange = NewCheck("数值无变化时跳过曲线重绘");
            AddRow(form2, "曲线重绘", _cbPlotOnChange);
            AddBlock(stack, form2);

            _paneAdv.Controls.Add(stack);
        }

        private static Panel NewCell(Control c)
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Fill;
            p.BackColor = Theme.Surface;
            p.Margin = new Padding(0, 0, 12, 0);
            c.Dock = DockStyle.Fill;
            p.Controls.Add(c);
            return p;
        }

        private Control BuildCurveRow(int i, bool cpu)
        {
            FlowLayoutPanel fl = new FlowLayoutPanel();
            fl.Dock = DockStyle.Fill;
            fl.FlowDirection = FlowDirection.LeftToRight;
            fl.WrapContents = false;
            fl.BackColor = Theme.Surface;
            fl.Margin = new Padding(0);
            fl.Padding = new Padding(0, 2, 0, 0);

            Label idx = new Label();
            idx.Text = (i + 1).ToString();
            idx.Font = Theme.Caption;
            idx.ForeColor = Theme.TextTertiary;
            idx.AutoSize = true;
            idx.Width = 16;
            idx.Margin = new Padding(0, 8, 4, 0);
            fl.Controls.Add(idx);

            NumericUpDown nt = NewNud(PresetCurves.MinTemp, PresetCurves.MaxTemp, 1, 50);
            nt.Margin = new Padding(0, 4, 2, 0);
            NumericUpDown np = NewNud(PresetCurves.MinPower, PresetCurves.MaxDuty, 5, 50);
            np.Margin = new Padding(0, 4, 2, 0);
            if (cpu) { _nudCpuT[i] = nt; _nudCpuP[i] = np; }
            else { _nudGpuT[i] = nt; _nudGpuP[i] = np; }
            nt.ValueChanged += delegate { MarkCurvesEdited(); };
            np.ValueChanged += delegate { MarkCurvesEdited(); };

            fl.Controls.Add(nt);
            fl.Controls.Add(NewUnit("℃"));
            fl.Controls.Add(np);
            fl.Controls.Add(NewUnit("%"));
            return fl;
        }

        private static Label NewUnit(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.Font = Theme.Caption;
            l.ForeColor = Theme.TextTertiary;
            l.AutoSize = true;
            l.Margin = new Padding(0, 8, 8, 0);
            return l;
        }

        private void BuildAboutPane()
        {
            TableLayoutPanel stack = NewStack();
            _lbAboutVer = NewLabel("版本 " + Application.ProductVersion, Theme.H2, Theme.TextPrimary);
            _lbAboutVer.Margin = new Padding(4, 24, 0, 0);
            _lbAboutVer.BackColor = Theme.Canvas;
            AddBlock(stack, _lbAboutVer);
            Label sign = NewLabel("BrzClevoFanControl · 原作者 Brz · 自由软件 · 本机适配版", Theme.Body, Theme.TextSecondary);
            sign.Margin = new Padding(4, 8, 0, 0);
            AddBlock(stack, sign);
            Label tips = NewLabel(
                "使用提示\r\n" +
                "· 已内置 Clevo EC 驱动（ClevoEcInfo / NTPort），启动时自动释放并加载；若系统未安装驱动服务，在监控页点「安装内置驱动」。\r\n" +
                "· 看门狗进程 EcWatchDog.exe 会在主程序被意外结束时自动把它重新拉起。\r\n" +
                "· 关闭窗口仅最小化到托盘，右键托盘图标可退出程序；退出或关机时风扇交回 EC 自动控制。",
                Theme.Caption, Theme.TextTertiary);
            tips.Margin = new Padding(4, 20, 0, 0);
            tips.AutoSize = false;
            tips.Size = new Size(480, 90);
            AddBlock(stack, tips);
            _paneAbout.Controls.Add(stack);
        }

        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            ToolStripMenuItem miShow = new ToolStripMenuItem("显示界面");
            miShow.Click += delegate { ShowMainForm(); };
            ToolStripMenuItem miExit = new ToolStripMenuItem("退出程序");
            miExit.Click += OnTrayExit;
            _trayMenu.Items.Add(miShow);
            _trayMenu.Items.Add(miExit);

            _tray = new NotifyIcon();
            _tray.Icon = Icon;
            _tray.Text = AppTitle;
            _tray.Visible = true;
            _tray.ContextMenuStrip = _trayMenu;
            _tray.DoubleClick += delegate { ShowMainForm(); };

            _tip = new ToolTip();
            _tip.AutoPopDelay = 8000;
            _tip.InitialDelay = 400;
            _tip.ReshowDelay = 200;
            _tip.ShowAlways = true;
            _tip.SetToolTip(_lbLegend, "阴影 = CPU / GPU 风扇功率（对应右轴 0–100%）");
            _tip.SetToolTip(_chart, "折线 = 温度（左轴 20–100℃）；阴影 = 风扇功率（右轴 0–100%）");
            if (_cardCpu != null) _tip.SetToolTip(_cardCpu, "转速每 2 秒刷新");
            if (_cardGpu != null) _tip.SetToolTip(_cardGpu, "转速每 2 秒刷新");
        }

        // ============================================================ 启动 / 生命周期
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            InitEc();
            LoadUiFromConfig();
            PositionOverlay();
            _timer.Start();
            WriteLog("App started:\t\t" + DateTime.Now.ToString());
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_cfg.StartMin)
            {
                HideToTray(false);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PositionOverlay();
        }

        /// <summary>内容区最大宽 1180 居中（最大化在 1920 屏上不再把指标卡/表单拉散）。</summary>
        private static void CenterHosted(Control c, Panel host)
        {
            EventHandler apply = delegate
            {
                Padding pad = host.Padding;
                int availW = host.ClientSize.Width - pad.Horizontal;
                int availH = host.ClientSize.Height - pad.Vertical;
                if (availW <= 0 || availH <= 0) return;
                int w = Math.Min(availW, ContentMaxWidth);
                c.Dock = DockStyle.None;
                c.Bounds = new Rectangle(pad.Left + (availW - w) / 2, pad.Top, w, availH);
            };
            host.Resize += apply;
            host.VisibleChanged += delegate { if (host.Visible) apply(host, EventArgs.Empty); };
            apply(host, EventArgs.Empty);
        }

        private void PositionOverlay()
        {
            if (_ecErrCard != null && _ecErrCard.Parent != null)
            {
                _ecErrCard.Bounds = _ecErrCard.Parent.ClientRectangle;
                _ecErrCard.BringToFront();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            bool isShutdown = (e.CloseReason == CloseReason.WindowsShutDown);
            if (isShutdown)
            {
                ApplyLogoutAction();
                EndWatchdog();
                WriteLog("关机");
                SaveAllQuiet();
                _timer.Stop();
                FanLogClose();
                return;
            }
            if (!_exiting)
            {
                e.Cancel = true;
                HideToTray(true);
                return;
            }
            ApplyLogoutAction();      // P0：用户退出也必须把风扇交回 EC（LogoutMode=auto 时 SetFanAuto；旧版 frmMain.cs:610-620 同语义）
            EndWatchdog();
            WriteLog("用户退出");
            SaveAllQuiet();
            _timer.Stop();
            FanLogClose();
        }

        private void HideToTray(bool userClosing)
        {
            Hide();
            WindowState = FormWindowState.Minimized;
            SaveAllQuiet();
            WriteLog(userClosing ? "隐藏到托盘" : "启动最小化");
            if (userClosing && _firstHideHintShown)
            {
                _firstHideHintShown = false;
                _tray.BalloonTipTitle = AppTitle;
                _tray.BalloonTipText = "程序仍在托盘运行，双击图标打开窗口，右键可退出。";
                _tray.BalloonTipIcon = ToolTipIcon.Info;
                _tray.ShowBalloonTip(2500);
            }
        }

        private void ShowMainForm()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            _mainTabs.Focus();
        }

        private void OnTrayExit(object sender, EventArgs e)
        {
            _exiting = true;
            Close();
            Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_timer != null) { _timer.Stop(); _timer.Dispose(); }
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
                if (_ec != null) { try { _ec.Dispose(); } catch { } _ec = null; }
            }
            base.Dispose(disposing);
        }

        // ============================================================ 配置 <-> UI
        private void LoadUiFromConfig()
        {
            _loadingUi = true;
            try
            {
                _cbStartMin.Checked = _cfg.StartMin;
                _cbEnaWdt.Checked = _cfg.EnableWdt;
                _cbIgnAbn.Checked = _cfg.IgnoreAbnormalHigh;
                _lbIgnWarn.Visible = _cfg.IgnoreAbnormalHigh;
                _cbOnlyVisible.Checked = _cfg.OnlyWhenVisible;
                _cbPlotOnChange.Checked = _cfg.PlotOnChange;

                _cbLogout.SelectedIndex = _cfg.LogoutMode == LogoutAction.Auto ? 0 : (_cfg.LogoutMode == LogoutAction.Max ? 1 : 2);
                _nudLogoutFix.Value = Math.Max(1, Math.Min(100, _cfg.LogoutFixVal));
                _nudLogoutFix.Enabled = _cfg.LogoutMode == LogoutAction.Fix;

                _cbRefresh.SelectedIndex = _cfg.RefreshMs == 200 ? 0 : (_cfg.RefreshMs == 500 ? 1 : 2);

                int seg = ModeToSegment(_cfg.StartPreset);
                _segStartMode.SetSelectedSilently(seg);
                _segMode.SetSelectedSilently(ModeToSegment(_mode));
                UpdateEmergencyUi();

                // 曲线编辑器
                LoadCurveEditor(_cfg.CpuT, _cfg.CpuP, _cfg.GpuT, _cfg.GpuP);
                UpdateSpark();

                // 开机自启
                RefreshAutoStartUi();
            }
            finally { _loadingUi = false; }
        }

        private static int ModeToSegment(FanMode m)
        {
            switch (m)
            {
                case FanMode.Quiet: return 0;
                case FanMode.Balanced: return 1;
                case FanMode.Performance: return 2;
                case FanMode.Custom: return 3;
                case FanMode.Auto: return 4;
                default: return -1;
            }
        }

        private static FanMode SegmentToMode(int idx)
        {
            switch (idx)
            {
                case 0: return FanMode.Quiet;
                case 1: return FanMode.Balanced;
                case 2: return FanMode.Performance;
                case 3: return FanMode.Custom;
                default: return FanMode.Auto;
            }
        }

        private void LoadCurveEditor(ushort[] ct, ushort[] cp, ushort[] gt, ushort[] gp)
        {
            _loadingUi = true;
            try
            {
                for (int i = 0; i < PresetCurves.PointCount; i++)
                {
                    _nudCpuT[i].Value = Clamp(ct[i], _nudCpuT[i]);
                    _nudCpuP[i].Value = Clamp(cp[i], _nudCpuP[i]);
                    _nudGpuT[i].Value = Clamp(gt[i], _nudGpuT[i]);
                    _nudGpuP[i].Value = Clamp(gp[i], _nudGpuP[i]);
                    ResetRowColor(i);
                }
            }
            finally { _loadingUi = false; }
            _curvesEdited = false;
            if (_lbCurveErr != null) _lbCurveErr.Visible = false;
        }

        private void LoadCurveEditor(ushort[] t, ushort[] p)
        {
            LoadCurveEditor(t, p, t, p);
        }

        private static decimal Clamp(ushort v, NumericUpDown n)
        {
            if (v < n.Minimum) return n.Minimum;
            if (v > n.Maximum) return n.Maximum;
            return v;
        }

        private void ResetRowColor(int i)
        {
            _nudCpuT[i].BackColor = Theme.InputBg; _nudCpuP[i].BackColor = Theme.InputBg;
            _nudGpuT[i].BackColor = Theme.InputBg; _nudGpuP[i].BackColor = Theme.InputBg;
        }

        private void MarkCurvesEdited()
        {
            if (_loadingUi) return;
            _curvesEdited = true;
            UpdateSpark();
        }

        private void UpdateSpark()
        {
            ushort[] ct = new ushort[PresetCurves.PointCount], cp = new ushort[PresetCurves.PointCount];
            ushort[] gt = new ushort[PresetCurves.PointCount], gp = new ushort[PresetCurves.PointCount];
            for (int i = 0; i < PresetCurves.PointCount; i++)
            {
                ct[i] = (ushort)_nudCpuT[i].Value; cp[i] = (ushort)_nudCpuP[i].Value;
                gt[i] = (ushort)_nudGpuT[i].Value; gp[i] = (ushort)_nudGpuP[i].Value;
            }
            if (_spark != null)
            {
                _spark.CpuT = ct; _spark.CpuP = cp; _spark.GpuT = gt; _spark.GpuP = gp;
                _spark.Invalidate();
            }
        }

        private void ReadCurveEditor(ushort[] ct, ushort[] cp, ushort[] gt, ushort[] gp)
        {
            for (int i = 0; i < PresetCurves.PointCount; i++)
            {
                ct[i] = (ushort)_nudCpuT[i].Value; cp[i] = (ushort)_nudCpuP[i].Value;
                gt[i] = (ushort)_nudGpuT[i].Value; gp[i] = (ushort)_nudGpuP[i].Value;
            }
        }

        private bool ValidateEditorCurves(out string err)
        {
            ushort[] ct = new ushort[PresetCurves.PointCount], cp = new ushort[PresetCurves.PointCount];
            ushort[] gt = new ushort[PresetCurves.PointCount], gp = new ushort[PresetCurves.PointCount];
            ReadCurveEditor(ct, cp, gt, gp);
            for (int i = 0; i < PresetCurves.PointCount; i++) ResetRowColor(i);
            string e; int bad;
            if (!PresetCurves.Validate(ct, cp, out e, out bad))
            {
                HighlightBadRow(bad, true);
                err = "CPU 曲线：" + e;
                return false;
            }
            if (!PresetCurves.Validate(gt, gp, out e, out bad))
            {
                HighlightBadRow(bad, false);
                err = "GPU 曲线：" + e;
                return false;
            }
            err = null;
            return true;
        }

        private void HighlightBadRow(int row, bool cpu)
        {
            if (row < 0 || row >= PresetCurves.PointCount) return;
            if (cpu) { _nudCpuT[row].BackColor = Theme.RedBg; _nudCpuP[row].BackColor = Theme.RedBg; }
            else { _nudGpuT[row].BackColor = Theme.RedBg; _nudGpuP[row].BackColor = Theme.RedBg; }
        }

        private void SaveAllQuiet()
        {
            try
            {
                if (WindowState == FormWindowState.Normal && Visible)
                {
                    _cfg.WinX = Left; _cfg.WinY = Top; _cfg.WinW = Width; _cfg.WinH = Height;
                }
                string err;
                _cfg.Save(out err);
            }
            catch { }
        }

        // ============================================================ 页签切换
        private void SwitchMainTab()
        {
            bool monitor = _mainTabs.SelectedIndex == 0;
            _pageMonitor.Visible = monitor;
            _pageSettings.Visible = !monitor;
            if (monitor) PositionOverlay();
        }

        private void SwitchSetTab()
        {
            _paneCommon.Visible = _setTabs.SelectedIndex == 0;
            _paneAdv.Visible = _setTabs.SelectedIndex == 1;
            _paneAbout.Visible = _setTabs.SelectedIndex == 2;
            _btnSave.Visible = _setTabs.SelectedIndex != 2;
            // 隐藏按钮后父面板不会自动重绘（会在「关于」页留下按钮残影），强制刷一次
            if (_footPanel != null) { _footPanel.Invalidate(true); _footPanel.Update(); }
            // 切回子页时回到顶部（AutoScroll 会记住上次滚动位置）
            Panel cur = _setTabs.SelectedIndex == 0 ? _paneCommon : (_setTabs.SelectedIndex == 1 ? _paneAdv : _paneAbout);
            if (cur != null) cur.AutoScrollPosition = new Point(0, 0);
            if (_setTabs.SelectedIndex == 2) _lbAboutVer.Text = "版本 " + Application.ProductVersion;
        }

        // ============================================================ EC
        private void InitEc()
        {
            if (_ec != null) { try { _ec.Dispose(); } catch { } _ec = null; }
            _ecReady = false;
            try
            {
                _ec = new ClevoEcInfo();
                _fanCount = _ec.GetFanCount();
                _ecVersion = SafeEcVersion();
                _ecReady = true;
                _ecErr = "";
            }
            catch (Exception ex)
            {
                _ecErr = ex.Message;
                _ecReady = false;
            }
            ApplyEcState();
        }

        private string SafeEcVersion()
        {
            try { return _ec.GetEcVersion() ?? ""; }
            catch { return ""; }
        }

        private void ApplyEcState()
        {
            _ecErrCard.Visible = !_ecReady;
            if (!_ecReady)
            {
                foreach (Control c in _ecErrCard.Controls)
                {
                    if (c.Name == "ecCode") c.Text = Shorten(_ecErr, 90);
                }
                _segMode.Enabled = false;
                _chart.Enabled = false;
                _cardCpu.TempText = "—"; _cardGpu.TempText = "—";
                _cardCpu.StatusWord = "无读数"; _cardGpu.StatusWord = "无读数";
                _cardCpu.StatusLevel = StatusLevel.Neutral; _cardGpu.StatusLevel = StatusLevel.Neutral;
                _cardCpu.PowerText = "—"; _cardGpu.PowerText = "—";
                _cardCpu.RpmText = "—"; _cardGpu.RpmText = "—";
                _cardCpu.TargetText = ""; _cardGpu.TargetText = "";
                _cardCpu.Invalidate(); _cardGpu.Invalidate();
                _status.SetEc(StatusLevel.Danger, "EC 未就绪");
                PositionOverlay();
            }
            else
            {
                _segMode.Enabled = true;
                _chart.Enabled = true;
                _status.SetEc(StatusLevel.Ok, "EC 正常 · 固件 " + _ecVersion);
                if (_enterModePending) EnterMode();
            }
        }

        private static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        // ============================================================ 定时循环
        private void OnTimerTick(object sender, EventArgs e)
        {
            _tick++;
            if (_tick - _lastControlTick >= ControlIntervalMs / TimerTickMs)
            {
                _lastControlTick = _tick;
                ControlStep();
            }
            bool visible = Visible && WindowState != FormWindowState.Minimized;
            if (!visible)
            {
                if (_cfg.OnlyWhenVisible) return;
            }
            int every = Math.Max(2, _cfg.RefreshMs / TimerTickMs);
            if (_tick - _lastUiTick >= every)
            {
                _lastUiTick = _tick;
                if (visible) UiStep(); else TrayStep();
            }
        }

        private void ControlStep()
        {
            if (!_ecReady) return;
            bool acquired = false;
            try
            {
                acquired = Mux.WaitOne(1000);
                if (!acquired) { MarkTempStale(); return; }   // 1.8.2：等锁超时 → 本步无新温度，标记陈旧

                if (_tick - _wdtCheckTick >= 20)
                {
                    _wdtCheckTick = _tick;
                    _wdtRunning = WatchdogRunning();
                }

                ECData2 d1 = _ec.GetECData(1);
                ECData2 d2 = _ec.GetECData(2);
                _cpuTemp = d1.Remote;
                _gpuTemp = d2.Remote;
                _cpuPct = d1.FanDuty * 100 / 255;
                _gpuPct = d2.FanDuty * 100 / 255;
                _cpuTempEff = SanitizeTemp(_cpuTemp, true);
                _gpuTempEff = SanitizeTemp(_gpuTemp, false);
                if (_cpuTempEff >= 0) _lastGoodTickCpu = _tick;
                if (_gpuTempEff >= 0) _lastGoodTickGpu = _tick;

                if (_mode == FanMode.Max && _emergencyUntil != DateTime.MinValue && DateTime.UtcNow >= _emergencyUntil)
                {
                    _emergencyUntil = DateTime.MinValue;
                    SetMode(_emergencyPrev, "应急满转已自动恢复");
                }

                if (_enterModePending) EnterMode();

                ApplyFans();

                // 转速读取节流（1.6.6）：ClevoEcInfo 的 RPM 读取在 EC 忙时会自旋等待（实测偶发 450–540ms/次），
                // 只在「窗口可见 + 当前在监控页」时读，名义 2s 一次；某次读得慢（>200ms）就把下一次间隔翻倍（上限 8s），
                // 连续读得快（<30ms）再回到 2s。托盘/最小化/设置页一律不读。
                // 温度/占空比读取与风扇写控制仍为 500ms，不受影响。
                if (_cfg.ShowRpm && Visible && WindowState != FormWindowState.Minimized
                    && _mainTabs != null && _mainTabs.SelectedIndex == 0
                    && _tick - _lastRpmTick >= _rpmIntervalTicks)
                {
                    _lastRpmTick = _tick;
                    _rpmSw.Restart();
                    _cpuRpm = SanitizeRpm(_ec.GetCpuFanRpm(), _cpuRpm);
                    _gpuRpm = SanitizeRpm(_ec.GetGpuFanRpm(), _gpuRpm);
                    double rpmMs = _rpmSw.Elapsed.TotalMilliseconds;
                    if (rpmMs > 200)
                    {
                        // EC 忙：这次读卡了，下一次间隔翻倍（上限 8s），并清空"读得快"计数
                        _rpmFastCnt = 0;
                        _rpmIntervalTicks = Math.Min(RpmIntervalTicks * 4, _rpmIntervalTicks * 2);
                    }
                    else if (rpmMs < 30 && ++_rpmFastCnt >= 4)
                    {
                        // 连续 4 次都读得快，才允许把间隔减半（避免刚降速又被一次卡顿打回）
                        _rpmFastCnt = 0;
                        _rpmIntervalTicks = Math.Max(RpmIntervalTicks, _rpmIntervalTicks / 2);
                    }
                }

                if (_cfg.EnableWdt && !_wdtRunning)
                {
                    StartWatchdog();
                    _wdtRunning = WatchdogRunning();
                }
                _ecErr = "";
            }
            catch (Exception ex)
            {
                _ecErr = ex.Message;
                MarkTempStale();   // 1.8.2：读失败 → 温度可能已陈旧，切模式时不能拿它瞬时对齐
                _status.ShowMessage(StatusLevel.Danger, "读取 EC 失败：" + Shorten(ex.Message, 40), 4000, null);
            }
            finally
            {
                if (acquired) { try { Mux.ReleaseMutex(); } catch { } }
            }
        }

        private void EnterMode()
        {
            _enterModePending = false;
            _writeCacheCpu = _writeCacheGpu = -1;
            _autoMaxCntCpu = _autoMaxCntGpu = 0;
            _autoHoldCpu = _autoHoldGpu = false;
            // 1.8.2：只清跳变确认器的挂起计数，不动它的可信参考温度（1.8.1 会把它重置成 80 / _seen=-1，
            //        导致低侧保护在切模式后失效、或把垃圾读数当成参考）
            _cpuGuard.ResetPending();
            _gpuGuard.ResetPending();
            if (_mode == FanMode.Auto)
            {
                _ec.SetFanAuto(1);
                _ec.SetFanAuto(2);
            }
            else if (_mode == FanMode.Max)
            {
                _ec.SetFanSpeed(1, 100);
                _ec.SetFanSpeed(2, 100);
                _writeCacheCpu = 100; _writeCacheGpu = 100;
            }
            // 1.8.1：进模式即把平滑器对齐到当前真实温度（不慢爬），缓存已清空保证下一次写 EC 必发
            ResetSmoothers();
        }

        private void ApplyFans()
        {
            if (_mode == FanMode.Auto)
            {
                AutoFollow(1, _cpuPct, ref _autoMaxCntCpu, ref _autoHoldCpu);
                AutoFollow(2, _gpuPct, ref _autoMaxCntGpu, ref _autoHoldGpu);
                return;
            }
            if (_mode == FanMode.Max)
            {
                WriteDuty(1, 100);
                WriteDuty(2, 100);
                return;
            }
            int ct = _cpuTempEff < 0 ? _cpuTemp : _cpuTempEff;
            int gt = _gpuTempEff < 0 ? _gpuTemp : _gpuTempEff;
            // 1.8.1：静音/均衡/性能/自定义走平滑器（AutoFollow、Max 满转、应急 60s 与高温逻辑均不经过这里）
            double dt = NextControlDtSec();
            _cpuOut = _cpuSmooth.Step(ct, dt);
            _gpuOut = _gpuSmooth.Step(gt, dt);
            WriteDuty(1, _cpuOut);
            WriteDuty(2, _gpuOut);
        }

        /// <summary>1.8.1：距上一控制步的实际秒数（不按 Timer tick 计数，避免 EC 忙时 WaitOne 拉长周期导致限速漂移）。
        /// 夹在 0.05–2s（1.8.2 把上限从 10s 压到 2s：异常/卡顿恢复后单步最多 +16pp，不会一次灌 60pp）。</summary>
        private double NextControlDtSec()
        {
            if (!_ctlSw.IsRunning) _ctlSw.Start();
            long now = _ctlSw.ElapsedMilliseconds;
            if (_lastCtlMs < 0) { _lastCtlMs = now; return ControlIntervalMs / 1000.0; }
            double dt = (now - _lastCtlMs) / 1000.0;
            _lastCtlMs = now;
            if (dt < 0.05) return 0.05;
            if (dt > 2.0) return 2.0;
            return dt;
        }

        /// <summary>1.8.2：本步没读到新温度（等锁超时 / 读 EC 抛异常）→ 标记陈旧，下次进模式改挂起对齐。</summary>
        private void MarkTempStale()
        {
            _lastGoodTickCpu = -100000;
            _lastGoodTickGpu = -100000;
        }

        /// <summary>1.8.1：平滑器瞬时对齐当前真实温度（切换模式/保存曲线后立刻按新曲线生效，不从旧档位慢爬）。
        /// 1.8.2：温度已陈旧（距上次有效读数 >2 个控制步 ≈1s，或压根没读到）时不再拿旧值对齐，
        ///        改为挂起，等下一个有效读数瞬时对齐。</summary>
        private void ResetSmoothers()
        {
            _lastCtlMs = -1;
            bool cpuFresh = _cpuTempEff >= 0 && _tick - _lastGoodTickCpu <= StaleTempTicks;
            bool gpuFresh = _gpuTempEff >= 0 && _tick - _lastGoodTickGpu <= StaleTempTicks;
            if (cpuFresh) _cpuSmooth.Reset(_cpuTempEff); else _cpuSmooth.ResetPending();
            if (gpuFresh) _gpuSmooth.Reset(_gpuTempEff); else _gpuSmooth.ResetPending();
            _cpuOut = _cpuSmooth.Output;
            _gpuOut = _gpuSmooth.Output;
        }

        /// <summary>Auto 模式：EC 自己调；EC 顶到 100% 时跟住（原程序行为），回落后交还 EC。</summary>
        private void AutoFollow(int fan, int pct, ref int cnt, ref bool hold)
        {
            if (pct >= 100)
            {
                cnt++;
                if (cnt > 3 && !hold)
                {
                    _ec.SetFanSpeed(fan, 100);
                    hold = true;
                }
            }
            else
            {
                if (hold)
                {
                    _ec.SetFanAuto(fan);
                    hold = false;
                }
                cnt = 0;
            }
        }

        private void WriteDuty(int fan, int pct)
        {
            if (pct < PresetCurves.MinDuty) pct = PresetCurves.MinDuty;
            if (pct > 100) pct = 100;
            int cache = (fan == 1) ? _writeCacheCpu : _writeCacheGpu;
            // 每 5 秒强制重写一次（1.8.1 改为按实际时间算：原来的 (_tick % 50)==0 因控制步的 _tick 恒为 5k+1 而永不成立）
            if (!_ctlSw.IsRunning) _ctlSw.Start();
            long nowMs = _ctlSw.ElapsedMilliseconds;
            long lastForce = (fan == 1) ? _lastForceCpuMs : _lastForceGpuMs;
            bool force = lastForce < 0 || (nowMs - lastForce) >= 5000;
            if (cache == pct && !force) return;
            _ec.SetFanSpeed(fan, pct);
            if (fan == 1) { _writeCacheCpu = pct; _lastForceCpuMs = nowMs; }
            else { _writeCacheGpu = pct; _lastForceGpuMs = nowMs; }
            // 1.8.1 诊断开关（--fanlog，默认关闭）：只记录真实发出的写 EC 事件
            if (FanLogEnabled)
                FanLog(DateTime.Now.ToString("HH:mm:ss.fff") + " write fan=" + fan + " pct=" + pct +
                       " kind=" + (cache == pct ? "force5s" : "change") +
                       " mode=" + (int)_mode + " temp=" + (fan == 1 ? _cpuTempEff : _gpuTempEff));
        }

        // 1.8.2：--fanlog 才打开的写入流水（默认关闭，正式运行不产生任何文件；文件超 2MB 自动截断重开）
        internal static bool FanLogEnabled;
        private static StreamWriter _fanLog;
        private const long FanLogMaxBytes = 2L * 1024 * 1024;
        private static long _fanLogBytes;

        private static void FanLog(string line)
        {
            try
            {
                if (_fanLog != null && _fanLogBytes >= FanLogMaxBytes)
                {
                    // 诊断用途：超上限直接截断重开，保留最新窗口（不无限增长）
                    try { _fanLog.Flush(); _fanLog.Close(); } catch { }
                    _fanLog = null;
                    _fanLogBytes = 0;
                }
                if (_fanLog == null)
                {
                    string p = Path.Combine(Path.GetTempPath(), "BrzClevoFanControl_fanlog.txt");
                    _fanLog = new StreamWriter(p, false) { AutoFlush = true };
                    _fanLogBytes = 0;
                }
                _fanLog.WriteLine(line);
                _fanLogBytes += line.Length + 2;   // 行内容纯 ASCII，字节数 ≈ 字符数 + CRLF
            }
            catch { }
        }

        /// <summary>退出时收尾诊断日志（--fanlog 未开启时无操作）。</summary>
        private static void FanLogClose()
        {
            try { if (_fanLog != null) { _fanLog.Flush(); _fanLog.Close(); } } catch { }
            _fanLog = null;
            _fanLogBytes = 0;
        }

        /// <summary>每控制周期调用一次的温度毛刺保护：低侧（EC 偶发读 0）+ 高侧（忽略异常高温开关）。</summary>
        /// <summary>转速有效性夹子（1.6.7）：EC 偶发小 ticks 会算出 7 万+ 的离谱转速，>6000 或 <0 一律丢弃，
        /// 沿用该风扇上一次有效值；首次就没有有效值则返回 -1（界面显示 —）。</summary>
        private static int SanitizeRpm(int rpm, int lastValid)
        {
            if (rpm < 0 || rpm > 6000) return lastValid;
            return rpm;
        }

        /// <summary>每控制周期调用一次的温度毛刺保护（1.8.2 抽成 TempSpikeGuard 纯逻辑类，可独立模拟测试）：
        /// 单步 >25℃ 跳变二次确认、极低读数沿用上限、≥95℃ 当步接受（安全不延迟）、可信参考只由 ≥25℃ 的读数更新。</summary>
        private int SanitizeTemp(int temp, bool cpu)
        {
            return (cpu ? _cpuGuard : _gpuGuard).Filter(temp, _cfg.IgnoreAbnormalHigh);
        }

        // ============================================================ UI 刷新
        private void UiStep()
        {
            bool rpmOn = _cfg.ShowRpm;
            bool visRpm = rpmOn;

            SetCard(_cardCpu, _cpuTempEff, _cpuPct, _cpuRpm, visRpm, true);
            SetCard(_cardGpu, _gpuTempEff, _gpuPct, _gpuRpm, visRpm, false);

            if (_ecReady)
            {
                // 曲线采样
                bool changed = !(Math.Abs(_chart.LastCpuT - _cpuTempEff) < 0.01f && Math.Abs(_chart.LastGpuT - _gpuTempEff) < 0.01f
                                 && Math.Abs(_chart.LastCpuP - _cpuPct) < 0.01f && Math.Abs(_chart.LastGpuP - _gpuPct) < 0.01f);
                bool repaint = !_cfg.PlotOnChange || changed || (_tick % 20 == 0);
                _chart.AddSample(_cpuTempEff, _gpuTempEff, _cpuPct, _gpuPct, repaint);
            }

            // 状态条
            if (_ecReady) _status.SetEc(StatusLevel.Ok, "EC 正常 · 固件 " + _ecVersion);
            if (_cfg.EnableWdt)
            {
                if (_wdtRunning) _status.SetWdt(StatusLevel.Ok, "看门狗 运行中");
                else
                {
                    _status.SetWdt(StatusLevel.Warn, "看门狗 未运行");
                }
            }
            else
            {
                _status.SetWdt(StatusLevel.Neutral, "看门狗 已停用");
            }

            // 高温提示（状态条右侧，不闪烁不弹窗）
            if (_ecReady && (_cpuTempEff >= PresetCurves.HardMaxTemp || _gpuTempEff >= PresetCurves.HardMaxTemp))
            {
                string t = _cpuTempEff >= PresetCurves.HardMaxTemp ? ("CPU 温度偏高 " + _cpuTempEff + "℃") : ("GPU 温度偏高 " + _gpuTempEff + "℃");
                if (_status.Message != t) _status.ShowMessage(StatusLevel.Danger, t, 0, null, "hitmp");
            }
            else if (_status.ActionId == "hitmp")
            {
                _status.ClearMessage();   // 温度回落：清掉高温提示，避免残留旧的异常读数
            }

            // 看门狗状态文字（设置页）
            if (_cfg.EnableWdt)
                _lbWdtState.Text = _wdtRunning ? "● 运行中" : "● 未运行";
            else
                _lbWdtState.Text = "● 已停用";
            _lbWdtState.ForeColor = _cfg.EnableWdt ? (_wdtRunning ? Theme.TextSuccess : Theme.TextWarning) : Theme.TextTertiary;

            UpdateTrayText();
        }

        private void TrayStep()
        {
            if (!_ecReady) return;
            UpdateTrayText();
        }

        private void UpdateTrayText()
        {
            if (!_ecReady) return;
            string t = "CPU " + _cpuTempEff + "℃ " + ModeText(_mode) + "\r\nGPU " + _gpuTempEff + "℃ " + _cpuPct + "%/" + _gpuPct + "%";
            if (t.Length > 63) t = t.Substring(0, 63);
            if (t != _lastTrayText)
            {
                _lastTrayText = t;
                try { _tray.Text = t; } catch { }
            }
        }

        private void SetCard(MetricCard card, int temp, int pct, int rpm, bool rpmShown, bool isCpu)
        {
            if (temp < 0)
            {
                card.TempText = "—";
                card.StatusWord = "无读数";
                card.StatusLevel = StatusLevel.Neutral;
                card.HighTemp = false;
                card.PowerText = "—";
            }
            else
            {
                card.TempText = temp.ToString();
                if (_mode == FanMode.Max)
                {
                    card.StatusWord = "最大";
                    card.StatusLevel = StatusLevel.Danger;
                }
                else if (temp >= PresetCurves.HardMaxTemp)
                {
                    card.StatusWord = "偏高";
                    card.StatusLevel = StatusLevel.Danger;
                }
                else if (pct < 5 && (!rpmShown || rpm == 0))
                {
                    card.StatusWord = "停转";
                    card.StatusLevel = StatusLevel.Neutral;
                }
                else
                {
                    card.StatusWord = "正常";
                    card.StatusLevel = StatusLevel.Ok;
                }
                card.HighTemp = temp >= PresetCurves.HardMaxTemp;
                card.PowerText = pct + "%";
            }

            if (rpmShown)
            {
                card.RpmLinkVisible = false;
                card.RpmText = (_ecReady && temp >= 0 && rpm >= 0) ? rpm.ToString() : "—";
            }
            else
            {
                card.RpmLinkVisible = true;
                card.RpmText = "—";
            }

            // 实时目标功率（钳制后的生效值）
            if (_ecReady && temp >= 0)
            {
                if (_mode == FanMode.Max) card.TargetText = "目标 100%";
                else if (_mode == FanMode.Auto) card.TargetText = "目标 由 EC 决定（当前 " + pct + "%）";
                else
                {
                    // 1.8.1：显示平滑后的当前输出（与真正写进 EC 的值一致，不再用瞬时温度跳字）
                    int tgt = isCpu ? _cpuOut : _gpuOut;
                    card.TargetText = tgt <= PresetCurves.MinDuty
                        ? ("目标 " + tgt + "%（已按最低 30% 执行）")
                        : ("目标 " + tgt + "%");
                }
            }
            else card.TargetText = "";

            card.Invalidate();
        }

        private void EnableRpmDisplay()
        {
            if (_cfg.ShowRpm) return;
            _cfg.ShowRpm = true;
            _status.ShowMessage(StatusLevel.Info, "已开启转速显示（会略微增加 CPU 占用）", 2500, null);
            string err;
            _cfg.Save(out err);
        }

        // ============================================================ 模式
        private void OnModeSegmentChanged(object sender, EventArgs e)
        {
            int idx = _segMode.SelectedIndex;
            if (idx < 0) return;
            FanMode m = SegmentToMode(idx);
            if (m == FanMode.Custom) _cfg.LoadCurves();   // I3：切回自定义必须重读 EcCurves.ini
            SetMode(m, "已切换到「" + ModeText(m) + "」");
        }

        private void SetMode(FanMode m, string message)
        {
            _mode = m;
            _enterModePending = true;
            if (m != FanMode.Max) { _emergencyUntil = DateTime.MinValue; }
            LoadActiveCurves();
            _segMode.SetSelectedSilently(ModeToSegment(m));
            UpdateEmergencyUi();
            if (!string.IsNullOrEmpty(message))
                _status.ShowMessage(StatusLevel.Info, message, 2500, null);
            if (_ecReady && _ec != null)
            {
                bool acquired = false;
                try
                {
                    acquired = Mux.WaitOne(1000);
                    if (acquired) EnterMode();
                }
                catch { }
                finally { if (acquired) { try { Mux.ReleaseMutex(); } catch { } } }
            }
            _cardCpu.Invalidate(); _cardGpu.Invalidate();
        }

        private void UpdateEmergencyUi()
        {
            bool em = _mode == FanMode.Max;
            _lblEmergency.Visible = em;
            if (em) _segMode.SetSelectedSilently(-1);
            _btnMax.Text = em ? "恢复正常模式" : "应急满转（Max）";
        }

        private void OnEmergencyClick(object sender, EventArgs e)
        {
            if (_mode == FanMode.Max)
            {
                RestoreEmergency();
                return;
            }
            DialogResult r = MessageBox.Show(this, "风扇将满转，噪声明显增大。确定？", AppTitle,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.OK) return;
            _emergencyPrev = _mode;
            _emergencyUntil = DateTime.UtcNow.AddSeconds(EmergencySeconds);
            SetMode(FanMode.Max, "已启用应急满转，" + EmergencySeconds + " 秒后自动恢复");
        }

        private void RestoreEmergency()
        {
            _emergencyUntil = DateTime.MinValue;
            FanMode back = _emergencyPrev;
            SetMode(back, "已恢复正常模式「" + ModeText(back) + "」");
        }

        private static string ModeText(FanMode m)
        {
            switch (m)
            {
                case FanMode.Quiet: return "静音";
                case FanMode.Balanced: return "均衡";
                case FanMode.Performance: return "性能";
                case FanMode.Custom: return "自定义";
                case FanMode.Auto: return "自动";
                case FanMode.Max: return "最大";
                default: return "";
            }
        }

        // ============================================================ 设置页事件
        private void OnSaveClick(object sender, EventArgs e)
        {
            if (_curvesEdited)
            {
                string cerr;
                if (!ValidateEditorCurves(out cerr))
                {
                    _lbCurveErr.Text = "  " + cerr;
                    _lbCurveErr.Visible = true;
                    _status.ShowMessage(StatusLevel.Danger, "曲线校验未通过，未保存", 4000, null);
                    return;
                }
                _lbCurveErr.Visible = false;
                ushort[] ct = new ushort[PresetCurves.PointCount], cp = new ushort[PresetCurves.PointCount];
                ushort[] gt = new ushort[PresetCurves.PointCount], gp = new ushort[PresetCurves.PointCount];
                ReadCurveEditor(ct, cp, gt, gp);
                _cfg.CpuT = ct; _cfg.CpuP = cp; _cfg.GpuT = gt; _cfg.GpuP = gp;
                string cerr2;
                if (!_cfg.SaveCurves(out cerr2))
                {
                    _status.ShowMessage(StatusLevel.Danger, "保存曲线失败：" + Shorten(cerr2, 40), 0, "重试", "save");
                    return;
                }
                _cfg.CurvesFromFile = true;
                _curvesEdited = false;
            }

            // 采集界面 -> 配置
            _cfg.StartMin = _cbStartMin.Checked;
            _cfg.EnableWdt = _cbEnaWdt.Checked;
            _cfg.IgnoreAbnormalHigh = _cbIgnAbn.Checked;
            _cfg.OnlyWhenVisible = _cbOnlyVisible.Checked;
            _cfg.PlotOnChange = _cbPlotOnChange.Checked;
            _cfg.LogoutMode = _cbLogout.SelectedIndex == 0 ? LogoutAction.Auto : (_cbLogout.SelectedIndex == 1 ? LogoutAction.Max : LogoutAction.Fix);
            _cfg.LogoutFixVal = (int)_nudLogoutFix.Value;
            _cfg.RefreshMs = _cbRefresh.SelectedIndex == 0 ? 200 : (_cbRefresh.SelectedIndex == 1 ? 500 : 1000);
            int startSeg = _segStartMode.SelectedIndex;
            FanMode newStart = startSeg < 0 ? FanMode.Balanced : SegmentToMode(startSeg);
            bool startChanged = newStart != _cfg.StartPreset;
            _cfg.StartPreset = newStart;

            if (WindowState == FormWindowState.Normal && Visible)
            {
                _cfg.WinX = Left; _cfg.WinY = Top; _cfg.WinW = Width; _cfg.WinH = Height;
            }

            string err;
            if (!_cfg.Save(out err))
            {
                _status.ShowMessage(StatusLevel.Danger, "保存失败：无法写入 AppSettings.ini（" + Shorten(err, 32) + "）", 0, "重试", "save");
                return;
            }
            _status.ShowMessage(StatusLevel.Ok, "✓ 设置已保存", 2500, null);

            if (!_cfg.EnableWdt) EndWatchdog();
            else if (!WatchdogRunning()) { StartWatchdog(); }

            if (startChanged && newStart != _mode)
            {
                SetMode(newStart, "默认模式已改为「" + ModeText(newStart) + "」并已生效");
            }
            if (_mode == FanMode.Custom) LoadActiveCurves();
            ResetSmoothers();   // 1.8.1：曲线改值保存后按新曲线瞬时对齐，不慢爬
        }

        private void OnApplyCurvesClick(object sender, EventArgs e)
        {
            string err;
            if (!ValidateEditorCurves(out err))
            {
                _lbCurveErr.Text = "  " + err;
                _lbCurveErr.Visible = true;
                _status.ShowMessage(StatusLevel.Danger, "曲线校验未通过", 4000, null);
                return;
            }
            _lbCurveErr.Visible = false;
            ushort[] ct = new ushort[PresetCurves.PointCount], cp = new ushort[PresetCurves.PointCount];
            ushort[] gt = new ushort[PresetCurves.PointCount], gp = new ushort[PresetCurves.PointCount];
            ReadCurveEditor(ct, cp, gt, gp);
            _cfg.CpuT = ct; _cfg.CpuP = cp; _cfg.GpuT = gt; _cfg.GpuP = gp;
            string cerr;
            if (!_cfg.SaveCurves(out cerr))
            {
                _status.ShowMessage(StatusLevel.Danger, "保存曲线失败", 4000, null);
                return;
            }
            _cfg.CurvesFromFile = true;
            _curvesEdited = false;
            SetMode(FanMode.Custom, "已应用自定义曲线");
        }

        private void OnWdtCheckChanged(object sender, EventArgs e)
        {
            if (_loadingUi) return;
            if (!_cbEnaWdt.Checked) EndWatchdog();
            else if (!WatchdogRunning()) StartWatchdog();
        }

        // ---------------------------------------------------------- 开机自启
        private void RefreshAutoStartUi()
        {
            bool prevLoading = _loadingUi;
            _loadingUi = true;
            try { RefreshAutoStartUiCore(); }
            finally { _loadingUi = prevLoading; }
        }

        private void RefreshAutoStartUiCore()
        {
            bool elevated = IsElevated();
            int exist = IsAutoStartRegistered();
            if (exist < 0)
            {
                _cbAutoStart.CheckState = CheckState.Indeterminate;
                _cbAutoStart.Enabled = false;
                _lbAutoStartHint.Text = "读取失败：以管理员身份运行本程序才能设置";
                _lbAutoStartHint.ForeColor = Theme.TextWarning;
                return;
            }
            if (!elevated)
            {
                _cbAutoStart.Enabled = false;
                _lbAutoStartHint.Text = "需以管理员身份运行本程序才能设置";
                _lbAutoStartHint.ForeColor = Theme.TextWarning;
            }
            else
            {
                _cbAutoStart.Enabled = true;
                _lbAutoStartHint.Text = "";
            }
            _cbAutoStart.CheckState = exist == 1 ? CheckState.Checked : CheckState.Unchecked;
        }

        private void OnAutoStartChanged(object sender, EventArgs e)
        {
            if (_loadingUi || !_cbAutoStart.Enabled) return;
            bool want = _cbAutoStart.Checked;
            if (SetAutoStart(want))
            {
                _status.ShowMessage(StatusLevel.Ok, want ? "已开启开机自启" : "已关闭开机自启", 2500, null);
                RefreshAutoStartUi();
            }
            else
            {
                _loadingUi = true;
                _cbAutoStart.CheckState = want ? CheckState.Unchecked : CheckState.Checked;
                _loadingUi = false;
                _status.ShowMessage(StatusLevel.Warn, "设置失败：需要管理员权限", 4000, null);
            }
        }

        private static bool IsElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        private static string RunKeyPath { get { return "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run"; } }

        private static string SelfExeName()
        {
            try { return Process.GetCurrentProcess().MainModule.ModuleName; }
            catch { return "BrzClevoFanControl.exe"; }
        }

        /// <summary>1=已登记 0=未登记 -1=读不到。</summary>
        private static int IsAutoStartRegistered()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, false))
                {
                    if (k == null) return 0;
                    string name = SelfExeName();
                    string[] names = k.GetValueNames();
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return 1;
                    }
                    return 0;
                }
            }
            catch { return -1; }
        }

        private static bool SetAutoStart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(RunKeyPath, true))
                {
                    if (k == null) return false;
                    string name = SelfExeName();
                    if (on)
                    {
                        string path = Process.GetCurrentProcess().MainModule.FileName;
                        k.SetValue(name, "\"" + path + "\"");
                    }
                    else
                    {
                        string[] names = k.GetValueNames();
                        for (int i = 0; i < names.Length; i++)
                        {
                            if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
                            {
                                k.DeleteValue(names[i], false);
                                break;
                            }
                        }
                    }
                }
                return true;
            }
            catch { return false; }
        }

        // ============================================================ 看门狗
        private static bool WatchdogRunning()
        {
            try { return Process.GetProcessesByName(WdtProcName).Length > 0; }
            catch { return false; }
        }

        private void StartWatchdog()
        {
            try
            {
                string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, WdtExeName);
                if (!File.Exists(exe)) return;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch { }
        }

        private void EndWatchdog()
        {
            try
            {
                Process[] ps = Process.GetProcessesByName(WdtProcName);
                for (int i = 0; i < ps.Length; i++)
                {
                    try { ps[i].Kill(); } catch { }
                }
            }
            catch { }
        }

        // ============================================================ 关机动作 / 异常兜底
        private void ApplyLogoutAction()
        {
            if (!_ecReady || _ec == null) return;
            bool acquired = false;
            try
            {
                acquired = Mux.WaitOne(1000);
                if (!acquired) return;
                if (_cfg.LogoutMode == LogoutAction.Auto)
                {
                    _ec.SetFanAuto(1); _ec.SetFanAuto(2);
                }
                else if (_cfg.LogoutMode == LogoutAction.Max)
                {
                    _ec.SetFanSpeed(1, 100); _ec.SetFanSpeed(2, 100);
                }
                else
                {
                    // 写 EC 路径统一 30% 地板（与曲线模式一致）
                    int v = Math.Max(PresetCurves.MinDuty, Math.Min(100, _cfg.LogoutFixVal));
                    _ec.SetFanSpeed(1, v); _ec.SetFanSpeed(2, v);
                }
            }
            catch { }
            finally { if (acquired) { try { Mux.ReleaseMutex(); } catch { } } }
        }

        /// <summary>致命异常兜底：优先交回 EC 自动；失败则拉满 100%。两个异常处理器共用。</summary>
        public static void EmergencyRecover()
        {
            bool acquired = false;
            try
            {
                acquired = Mux.WaitOne(500);
                if (!acquired) acquired = Mux.WaitOne(500);
                try
                {
                    if (_recoverEc == null) _recoverEc = new ClevoEcInfo();
                    try
                    {
                        _recoverEc.SetFanAuto(1);
                        _recoverEc.SetFanAuto(2);
                    }
                    catch
                    {
                        try { _recoverEc.SetFanSpeed(1, 100); _recoverEc.SetFanSpeed(2, 100); } catch { }
                    }
                }
                finally { if (acquired) { try { Mux.ReleaseMutex(); } catch { } } }
            }
            catch { }
        }

        // ============================================================ 杂项
        /// <summary>1.7.0：把 exe 内置的原厂驱动安装包释放到临时目录并提权启动安装器（结果走状态条 toast）。</summary>
        private void OnInstallDriverClick(object sender, EventArgs e)
        {
            string msg;
            bool ok = EcDriverBootstrap.InstallEmbeddedDriver(out msg);
            WriteLog("[EcDriver] 点击安装内置驱动 → " + msg);
            _status.ShowMessage(ok ? StatusLevel.Ok : StatusLevel.Warn, msg, 6000, null);
        }

        private void OnStatusAction(object sender, EventArgs e)
        {
            // 只认显式 action id，不做文案子串匹配
            switch (_status.ActionId)
            {
                case "save":
                    OnSaveClick(this, EventArgs.Empty);
                    break;
            }
        }

        internal static void WriteLog(string line)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debugLog.ini");
                if (!File.Exists(path)) File.WriteAllText(path, "");
                using (StreamWriter w = new StreamWriter(path, true))
                {
                    w.WriteLine(line);
                }
            }
            catch { }
        }
    }
}
