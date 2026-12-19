using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>主窗口：标题栏、计划列表、下一次执行卡片、偏好设置与系统托盘</summary>
    internal sealed class MainForm : Form
    {
        private const float TitleH = 56f;
        private static readonly RectangleF CloseRect = new RectangleF(Theme.FormW - 20f - 36f, 10f, 36f, 36f);
        private static readonly RectangleF HelpTipRect = new RectangleF(Theme.FormW - 20f - 36f - 12f - 118f, 14f, 118f, 28f);

        private readonly bool _startMinimized;
        private bool _allowVisible;
        private bool _exiting;
        private bool _executing;

        private readonly AppConfig _config;
        private readonly Scheduler _scheduler;

        private PlanListControl _planList;
        private HeroPanel _hero;
        private SettingsPanel _settings;
        private System.Windows.Forms.Timer _timer;
        private NotifyIcon _tray;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _pauseMenuItem;
        private Icon _appIcon;
        private Icon _trayIcon;

        private AlertForm _alert;
        private Plan _alertPlan;
        private DateTime _alertOcc;
        private bool _autoStart;
        private bool _trayBalloonShown;
        private bool _hoverClose;

        public MainForm(bool startMinimized)
        {
            _startMinimized = startMinimized;
            _allowVisible = !startMinimized;

            Text = Theme.WindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = true;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = Theme.Bg;
            Font = Theme.Ui(13f);

            ClientSize = new Size(Theme.Px(Theme.FormW), Theme.Px(Theme.FormH));
            Region = new Region(Theme.RoundRect(new RectangleF(0f, 0f, ClientSize.Width, ClientSize.Height), Theme.FormRadius * Theme.Scale));

            _appIcon = LoadIcon(false);
            _trayIcon = LoadIcon(true);
            Icon = _appIcon;

            // 在鼠标所在的显示器居中显示
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);

            _config = Store.Load();
            try { AutoStartManager.SyncPathIfEnabled(); } catch { }
            try { _autoStart = AutoStartManager.IsEnabled(); } catch { _autoStart = false; }

            _scheduler = new Scheduler(_config);
            _scheduler.Due += OnSchedulerDue;
            _scheduler.StateChanged += OnSchedulerStateChanged;

            BuildChildren();
            BuildTray();
            BuildTimer();

            // 提前创建窗口句柄，确保以 --minimized 启动时也能被第二实例找到
            if (!IsHandleCreated) CreateHandle();
            UpdateDynamic(DateTime.Now);
            if (_startMinimized) BeginInvoke(new Action(NativeMethods.TrimWorkingSet));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startMinimized && !_allowVisible)
            {
                if (!IsHandleCreated) CreateHandle();
                return;
            }
            base.SetVisibleCore(value);
        }

        private Icon LoadIcon(bool small)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream("GuiShi.app.ico"))
            {
                if (small) return new Icon(s, SystemInformation.SmallIconSize);
                return new Icon(s);
            }
        }

        private void BuildChildren()
        {
            _planList = new PlanListControl();
            _planList.SetBounds(Theme.Px(28f), Theme.Px(80f), Theme.Px(680f), Theme.Px(632f));
            _planList.AddRequested += delegate { OpenEditor(null); };
            _planList.EditRequested += delegate(Plan p) { OpenEditor(p); };
            _planList.ToggleRequested += OnPlanToggleRequested;
            _planList.Bind(_config);

            _hero = new HeroPanel();
            _hero.SetBounds(Theme.Px(728f), Theme.Px(80f), Theme.Px(364f), Theme.Px(284f));

            _settings = new SettingsPanel();
            _settings.SetBounds(Theme.Px(728f), Theme.Px(380f), Theme.Px(364f), Theme.Px(332f));
            _settings.AutoStartToggleRequested += OnAutoStartToggle;
            _settings.LeadChanged += OnLeadChanged;
            _settings.PauseAllChanged += OnPauseAllRequested;
            _settings.Bind(_config);

            Controls.Add(_planList);
            Controls.Add(_hero);
            Controls.Add(_settings);
        }

        private void BuildTray()
        {
            _menu = new ContextMenuStrip();
            _menu.ShowImageMargin = false;
            _menu.ShowCheckMargin = false;
            _menu.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            _menu.BackColor = Theme.Surface2;
            _menu.ForeColor = Theme.Text;
            _menu.Renderer = new DarkMenuRenderer();
            _menu.Padding = new Padding(6, 6, 6, 6);

            ToolStripMenuItem openItem = new ToolStripMenuItem("打开主界面");
            openItem.Padding = new Padding(6, 4, 22, 4);
            openItem.Click += delegate { RestoreFromTray(); };

            _pauseMenuItem = new ToolStripMenuItem("暂停全部计划");
            _pauseMenuItem.Padding = new Padding(6, 4, 22, 4);
            _pauseMenuItem.Click += delegate { TogglePauseAll(!_config.PauseAll); };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Padding = new Padding(6, 4, 22, 4);
            exitItem.Tag = "danger";
            exitItem.Click += delegate { ExitFromTray(); };

            _menu.Items.Add(openItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_pauseMenuItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(exitItem);
            _menu.Opening += delegate
            {
                _pauseMenuItem.Text = _config.PauseAll ? "恢复全部计划" : "暂停全部计划";
                if (_menu.Region != null)
                {
                    _menu.Region.Dispose();
                    _menu.Region = null;
                }
                if (_menu.Width > 0 && _menu.Height > 0)
                {
                    _menu.Region = new Region(Theme.RoundRect(new RectangleF(0f, 0f, _menu.Width, _menu.Height), 8f * Theme.Scale));
                }
            };

            _tray = new NotifyIcon();
            _tray.Icon = _trayIcon;
            _tray.Text = "归时 · 定时关机";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
            _tray.BalloonTipClicked += delegate { RestoreFromTray(); };
        }

        private void BuildTimer()
        {
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 500;
            _timer.Tick += OnTimerTick;
            _timer.Start();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (_executing) return;
            DateTime now = DateTime.Now;
            _scheduler.Tick(now);
            if (_executing) return;
            if (_alert != null) _alert.UpdateCountdown(now);
            if (_executing) return;
            UpdateDynamic(now);
        }

        // 计划状态与调度

        private void OnSchedulerStateChanged()
        {
            SaveConfigSafe();
            if (!Visible) ShowTrayBalloon("一次性计划已结束", "计划时间已过，未执行。");
        }

        private void OnSchedulerDue(Plan plan, DateTime occurrence, int lead)
        {
            SaveConfigSafe();
            if (lead <= 0)
            {
                ExecutePlan(plan);
                return;
            }

            _scheduler.Hold = true;
            _alertPlan = plan;
            _alertOcc = occurrence;
            Rectangle wa = Visible ? Screen.FromControl(this).WorkingArea : Screen.PrimaryScreen.WorkingArea;
            AlertForm alert = new AlertForm(plan, occurrence, lead, wa);
            _alert = alert;
            alert.ExecuteRequested += OnAlertExecuteRequested;
            alert.CancelRequested += OnAlertCancelRequested;
            alert.FormClosed += delegate
            {
                if (_alert == alert)
                {
                    _alert = null;
                    _alertPlan = null;
                    _scheduler.Hold = false;
                }
                if (!_executing && !_exiting) UpdateDynamic(DateTime.Now);
            };
            alert.Show();
            alert.UpdateCountdown(DateTime.Now);
            NativeMethods.SetForegroundWindow(alert.Handle);
            try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
            UpdateDynamic(DateTime.Now);
        }

        private void OnAlertCancelRequested(object sender, EventArgs e)
        {
            AlertForm alert = (AlertForm)sender;
            if (_alert == alert)
            {
                _alert = null;
                _alertPlan = null;
            }
            _scheduler.Hold = false;
            if (_executing || _exiting) return;
            UpdateDynamic(DateTime.Now);
            if (!Visible)
            {
                ShowTrayBalloon("已取消本次" + Texts.ActionVerb(alert.Plan.Action),
                    "计划 " + alert.Plan.Hour.ToString("00") + ":" + alert.Plan.Minute.ToString("00") + " 本次不会执行。");
            }
        }

        private void OnAlertExecuteRequested(object sender, EventArgs e)
        {
            AlertForm alert = (AlertForm)sender;
            if (_alert == alert)
            {
                _alert = null;
                _alertPlan = null;
            }
            _scheduler.Hold = false;
            if (_executing || _exiting) return;
            ExecutePlan(alert.Plan);
        }

        private void CancelActiveAlertSilently()
        {
            if (_alert == null) return;
            AlertForm alert = _alert;
            _alert = null;
            _alertPlan = null;
            _scheduler.Hold = false;
            alert.CancelSilently();
        }

        private void ExecutePlan(Plan plan)
        {
            if (plan == null) return;
            _executing = true;
            string args = plan.Action == PlanAction.Restart ? "/r /f /t 0" : "/s /f /t 0";
            try
            {
                string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "shutdown.exe");
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                _executing = false;
                ShowError("无法执行自动" + Texts.ActionVerb(plan.Action), "调用系统关机命令失败：" + ex.Message);
            }
            UpdateDynamic(DateTime.Now);
        }

        private void OnPlanToggleRequested(Plan plan)
        {
            if (plan == null || plan.Completed) return;
            if (_alertPlan != null && _alertPlan.Id == plan.Id)
            {
                CancelActiveAlertSilently();
            }
            plan.Enabled = !plan.Enabled;
            SaveConfigSafe();
            UpdateDynamic(DateTime.Now);
        }

        private void OpenEditor(Plan plan)
        {
            if (_alert != null) CancelActiveAlertSilently();
            using (PlanEditDialog dlg = new PlanEditDialog(plan, DateTime.Now, Bounds))
            {
                DialogResult dr = dlg.ShowDialog(this);
                if (dr == DialogResult.OK && dlg.Result != null)
                {
                    if (dlg.Deleted)
                    {
                        if (plan != null)
                        {
                            _config.Plans.RemoveAll(delegate(Plan p) { return p.Id == plan.Id; });
                        }
                    }
                    else if (plan == null)
                    {
                        _config.Plans.Add(dlg.Result);
                    }
                    else
                    {
                        int idx = _config.Plans.FindIndex(delegate(Plan p) { return p.Id == plan.Id; });
                        if (idx >= 0) _config.Plans[idx] = dlg.Result;
                    }
                    SortPlans();
                    SaveConfigSafe();
                }
            }
            Activate();
            UpdateDynamic(DateTime.Now);
        }

        private void SortPlans()
        {
            _config.Plans.Sort(delegate(Plan a, Plan b)
            {
                int c = a.Hour.CompareTo(b.Hour);
                if (c != 0) return c;
                c = a.Minute.CompareTo(b.Minute);
                if (c != 0) return c;
                return string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.CurrentCulture);
            });
        }

        private void TogglePauseAll(bool pause)
        {
            if (_config.PauseAll == pause) return;
            if (pause) CancelActiveAlertSilently();
            _config.PauseAll = pause;
            SaveConfigSafe();
            UpdateDynamic(DateTime.Now);
        }

        private void OnPauseAllRequested(bool pause)
        {
            TogglePauseAll(pause);
        }

        private void OnAutoStartToggle(bool want)
        {
            try
            {
                AutoStartManager.SetEnabled(want);
                _autoStart = AutoStartManager.IsEnabled();
            }
            catch (Exception ex)
            {
                try { _autoStart = AutoStartManager.IsEnabled(); } catch { _autoStart = false; }
                ShowError("设置开机自启动失败", ex.Message);
            }
            _settings.UpdateState(_autoStart, _config.LeadSeconds, _config.PauseAll);
        }

        private void OnLeadChanged(int lead)
        {
            if (_config.LeadSeconds == lead) return;
            _config.LeadSeconds = lead;
            SaveConfigSafe();
            UpdateDynamic(DateTime.Now);
        }

        private void SaveConfigSafe()
        {
            try
            {
                Store.Save(_config);
            }
            catch (Exception ex)
            {
                ShowError("保存计划失败", "无法写入配置文件：" + ex.Message);
            }
        }

        private void ShowError(string title, string message)
        {
            MessageBox.Show(message, "归时 · " + title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ShowTrayBalloon(string title, string text)
        {
            if (_tray == null) return;
            _tray.ShowBalloonTip(2800, title, text, ToolTipIcon.None);
        }

        // 动态刷新

        private void UpdateDynamic(DateTime now)
        {
            string pendingId = _alertPlan != null ? _alertPlan.Id : "";
            _planList.SetPending(pendingId);
            _planList.RefreshState(now);
            _settings.UpdateState(_autoStart, _config.LeadSeconds, _config.PauseAll);
            _pauseMenuItem.Text = _config.PauseAll ? "恢复全部计划" : "暂停全部计划";

            // 主卡片状态
            HeroMode mode;
            Plan plan = null;
            DateTime occ = default(DateTime);
            bool hasOcc = false;
            long remaining = 0;

            if (_alert != null && _alertPlan != null)
            {
                mode = HeroMode.Pending;
                plan = _alertPlan;
                occ = _alertOcc;
                hasOcc = true;
                remaining = Math.Max(0L, (long)Math.Ceiling((_alertOcc - now).TotalSeconds));
            }
            else
            {
                Plan nextPlan;
                DateTime nextOcc;
                bool hasNext = ScheduleMath.TryFindNext(_config, now, out nextPlan, out nextOcc);
                if (_config.PauseAll && hasNext)
                {
                    mode = HeroMode.Paused;
                    plan = nextPlan;
                    occ = nextOcc;
                    hasOcc = true;
                    remaining = Math.Max(0L, (long)Math.Ceiling((nextOcc - now).TotalSeconds));
                }
                else if (hasNext)
                {
                    mode = HeroMode.Upcoming;
                    plan = nextPlan;
                    occ = nextOcc;
                    hasOcc = true;
                    remaining = Math.Max(0L, (long)Math.Ceiling((nextOcc - now).TotalSeconds));
                }
                else
                {
                    mode = _config.Plans.Count > 0 ? HeroMode.NoActive : HeroMode.Empty;
                }
            }
            _hero.UpdateState(mode, plan, hasOcc, occ, now, remaining);

            // 托盘提示文字
            string tip;
            if (_alert != null && _alertPlan != null)
            {
                tip = "归时 · 即将" + Texts.ActionVerb(_alertPlan.Action) + "，右键可退出";
            }
            else if (_config.PauseAll)
            {
                tip = "归时 · 全部计划已暂停";
            }
            else
            {
                Plan np;
                DateTime no;
                if (ScheduleMath.TryFindNext(_config, now, out np, out no))
                {
                    tip = "归时 · 下次" + Texts.ActionVerb(np.Action) + " " + Texts.RelativeDay(no.Date, now) + " " + no.ToString("HH:mm");
                }
                else
                {
                    tip = "归时 · 暂无待执行计划";
                }
            }
            if (_tray != null && _tray.Text != tip) _tray.Text = tip;
        }

        // 托盘、显示与退出

        private void RestoreFromTray()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RestoreFromTray));
                return;
            }
            _allowVisible = true;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            Activate();
            BringToFront();
            NativeMethods.SetForegroundWindow(Handle);
            UpdateDynamic(DateTime.Now);
        }

        private void HideToTray()
        {
            if (!Visible) return;
            Hide();
            if (!_trayBalloonShown)
            {
                _trayBalloonShown = true;
                ShowTrayBalloon("归时已最小化到托盘", "关机计划会继续执行，右键托盘图标可退出。");
            }
            NativeMethods.TrimWorkingSet();
        }

        private void ExitFromTray()
        {
            if (_exiting) return;
            _exiting = true;
            CancelActiveAlertSilently();
            try { Store.Save(_config); } catch { }
            if (_timer != null) _timer.Stop();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            Close();
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_exiting)
            {
                base.OnFormClosing(e);
                return;
            }
            if (e.CloseReason == CloseReason.UserClosing)
            {
                // 右上角关闭按钮、Alt+F4 均只最小化到托盘
                e.Cancel = true;
                if (Visible) BeginInvoke(new Action(HideToTray));
                return;
            }
            // Windows 关机 / 注销 / 任务管理器结束进程时允许退出
            CancelActiveAlertSilently();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
            if (_menu != null)
            {
                _menu.Dispose();
                _menu = null;
            }
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_SHOW_MAIN)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
        }

        // 标题栏绘制与交互

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);

            // 顶部微弱渐变，让标题栏与内容区自然衔接
            using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(0f, 0f, Theme.FormW, 190f),
                       Color.FromArgb(17, 30, 26), Theme.Bg, LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, 0f, 0f, Theme.FormW, 190f);
            }

            // 品牌标识
            RectangleF logo = new RectangleF(28f, 14f, 28f, 28f);
            Theme.FillRounded(g, Theme.Accent, logo, 8f);
            Theme.DrawPower(g, 42f, 28.5f, 6.4f, Theme.AccentInk, 2.1f);
            using (Font brand = Theme.Ui(17f, FontStyle.Bold))
            {
                Theme.DrawText(g, "归时", brand, Theme.Text, new RectangleF(66f, 13f, 56f, 30f), Theme.SfLeft);
            }
            using (Pen div = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(div, 118f, 20f, 118f, 36f);
            }
            using (Font sub = Theme.Ui(13f))
            {
                Theme.DrawText(g, "定时关机", sub, Theme.TextSecondary, new RectangleF(130f, 13f, 120f, 30f), Theme.SfLeft);
            }

            // 右上角关闭按钮（仅最小化到托盘）
            if (_hoverClose)
            {
                Theme.FillRounded(g, Theme.Surface2, CloseRect, 10f);
            }
            Theme.DrawClose(g, CloseRect.X + 18f, CloseRect.Y + 18f, 5.2f, _hoverClose ? Theme.Text : Theme.TextSecondary, 1.9f);

            if (_hoverClose)
            {
                Theme.FillRounded(g, Theme.SurfaceHover, HelpTipRect, 8f);
                Theme.StrokeRounded(g, Theme.BorderStrong, 1f, HelpTipRect, 8f);
                using (Font tipFont = Theme.Ui(12f))
                {
                    Theme.DrawText(g, "最小化到托盘", tipFont, Theme.Text, HelpTipRect, Theme.SfCenter);
                }
            }

            // 外边框
            Theme.StrokeRounded(g, Theme.Border, 1f, new RectangleF(0.5f, 0.5f, Theme.FormW - 1f, Theme.FormH - 1f), Theme.FormRadius);
        }

        private PointF ToLogical(MouseEventArgs e)
        {
            return new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = ToLogical(e);
            bool hover = p.Y < TitleH && In(CloseRect, p);
            if (hover != _hoverClose)
            {
                _hoverClose = hover;
                Cursor = hover ? Cursors.Hand : Cursors.Default;
                Invalidate(new Rectangle(0, 0, Theme.Px(Theme.FormW), Theme.Px(68f)));
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_hoverClose) return;
            _hoverClose = false;
            Cursor = Cursors.Default;
            Invalidate(new Rectangle(0, 0, Theme.Px(Theme.FormW), Theme.Px(68f)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = ToLogical(e);
            if (p.Y < TitleH && In(CloseRect, p))
            {
                HideToTray();
                return;
            }
            if (p.Y < TitleH)
            {
                // 拖动无边框窗口
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, (IntPtr)NativeMethods.HTCAPTION, IntPtr.Zero);
            }
        }

        private static bool In(RectangleF r, PointF p)
        {
            return p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        }
    }
}
