using System;
using System.Drawing;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>右侧偏好设置卡片：开机自启动、执行前提醒、全部计划暂停</summary>
    internal sealed class SettingsPanel : Control
    {
        private const float W = 364f;
        private const float H = 332f;

        private static readonly int[] LeadOptions = { 60, 30, 10, 0 };
        private static readonly string[] LeadLabels = { "1 分钟", "30 秒", "10 秒", "不提醒" };

        private AppConfig _config;
        private bool _autoStart;
        private int _lead = 60;
        private bool _pauseAll;

        private readonly RectangleF _autoRow = new RectangleF(14f, 74f, 336f, 56f);
        private readonly RectangleF _pauseRow = new RectangleF(14f, 256f, 336f, 56f);
        private readonly RectangleF _autoSwitch = new RectangleF(W - 24f - 46f, 86f, 46f, 26f);
        private readonly RectangleF _pauseSwitch = new RectangleF(W - 24f - 46f, 270f, 46f, 26f);
        private RectangleF[] _leadRects = new RectangleF[4];

        private bool _hoverAutoRow;
        private bool _hoverPauseRow;
        private int _hoverLead = -1;

        public event Action<bool> AutoStartToggleRequested;
        public event Action<int> LeadChanged;
        public event Action<bool> PauseAllChanged;

        public SettingsPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        public void Bind(AppConfig config)
        {
            _config = config;
            _lead = config.LeadSeconds;
            _pauseAll = config.PauseAll;
            Invalidate();
        }

        public void UpdateState(bool autoStart, int lead, bool pauseAll)
        {
            if (_autoStart == autoStart && _lead == lead && _pauseAll == pauseAll) return;
            _autoStart = autoStart;
            _lead = lead;
            _pauseAll = pauseAll;
            Invalidate();
        }

        private static bool In(RectangleF r, PointF p)
        {
            return p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);

            RectangleF box = new RectangleF(0f, 0f, W, H);
            Theme.FillRounded(g, Theme.Surface, box, 20f);
            Theme.StrokeRounded(g, Theme.Border, 1f, box, 20f);

            using (Font titleFont = Theme.Ui(17f, FontStyle.Bold))
            {
                Theme.DrawText(g, "偏好设置", titleFont, Theme.Text, new RectangleF(24f, 20f, 200f, 26f), Theme.SfLeft);
            }
            using (Font subFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "安静地待在托盘，只在需要时出现", subFont, Theme.TextMuted, new RectangleF(24f, 46f, 310f, 20f), Theme.SfLeft);
            }

            // 行悬浮底色
            if (_hoverAutoRow) Theme.FillRounded(g, Color.FromArgb(20, 242, 246, 241), _autoRow, 12f);
            if (_hoverPauseRow) Theme.FillRounded(g, Color.FromArgb(20, 242, 246, 241), _pauseRow, 12f);

            // 开机自启动
            using (Font labelFont = Theme.Ui(14f, FontStyle.Bold))
            using (Font descFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "开机自启动", labelFont, Theme.Text, new RectangleF(24f, 79f, 240f, 24f), Theme.SfLeft);
                Theme.DrawText(g, "登录 Windows 后静默进入托盘", descFont, Theme.TextSecondary, new RectangleF(24f, 103f, 260f, 20f), Theme.SfLeft);
                Theme.DrawSwitch(g, _autoSwitch, _autoStart, _hoverAutoRow, true);
            }

            // 分隔线
            using (Pen line = new Pen(Theme.BorderSoft, 1f))
            {
                g.DrawLine(line, 24f, 140f, W - 24f, 140f);
            }

            // 执行前提醒
            using (Font labelFont = Theme.Ui(14f, FontStyle.Bold))
            using (Font descFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "执行前提醒", labelFont, Theme.Text, new RectangleF(24f, 151f, 240f, 24f), Theme.SfLeft);
                Theme.DrawText(g, "到点前弹出倒计时，可随时取消", descFont, Theme.TextSecondary, new RectangleF(24f, 175f, 300f, 20f), Theme.SfLeft);
            }
            using (Font pillFont = Theme.Ui(12f, FontStyle.Bold))
            {
                float x = 24f;
                for (int i = 0; i < LeadOptions.Length; i++)
                {
                    string label = LeadLabels[i];
                    float w = Theme.MeasureWidth(g, label, pillFont) + 22f;
                    RectangleF r = new RectangleF(x, 201f, w, 28f);
                    _leadRects[i] = r;
                    bool active = _lead == LeadOptions[i];
                    if (active)
                    {
                        Theme.FillRounded(g, Theme.Accent, r, 8f);
                        Theme.DrawText(g, label, pillFont, Theme.AccentInk, r, Theme.SfCenter);
                    }
                    else
                    {
                        Theme.FillRounded(g, _hoverLead == i ? Theme.SurfaceHover : Theme.Surface2, r, 8f);
                        Theme.StrokeRounded(g, _hoverLead == i ? Theme.BorderStrong : Theme.BorderSoft, 1f, r, 8f);
                        Theme.DrawText(g, label, pillFont, _hoverLead == i ? Theme.Text : Theme.TextSecondary, r, Theme.SfCenter);
                    }
                    x += w + 6f;
                }
            }

            // 分隔线
            using (Pen line = new Pen(Theme.BorderSoft, 1f))
            {
                g.DrawLine(line, 24f, 243f, W - 24f, 243f);
            }

            // 全部计划
            using (Font labelFont = Theme.Ui(14f, FontStyle.Bold))
            using (Font descFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "全部计划", labelFont, Theme.Text, new RectangleF(24f, 261f, 240f, 24f), Theme.SfLeft);
                Theme.DrawText(g, "临时暂停所有自动关机计划", descFont, Theme.TextSecondary, new RectangleF(24f, 285f, 270f, 20f), Theme.SfLeft);
                Theme.DrawSwitch(g, _pauseSwitch, _pauseAll, _hoverPauseRow, true);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);

            bool oldAuto = _hoverAutoRow, oldPause = _hoverPauseRow;
            int oldLead = _hoverLead;

            _hoverAutoRow = In(_autoRow, p);
            _hoverPauseRow = In(_pauseRow, p);
            _hoverLead = -1;
            if (!_hoverAutoRow && !_hoverPauseRow)
            {
                for (int i = 0; i < _leadRects.Length; i++)
                {
                    if (In(_leadRects[i], p)) { _hoverLead = i; break; }
                }
            }

            if (oldAuto != _hoverAutoRow || oldPause != _hoverPauseRow || oldLead != _hoverLead)
            {
                Cursor = (_hoverAutoRow || _hoverPauseRow || _hoverLead >= 0) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_hoverAutoRow && !_hoverPauseRow && _hoverLead < 0) return;
            _hoverAutoRow = false;
            _hoverPauseRow = false;
            _hoverLead = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _config == null) return;
            PointF p = new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);

            if (In(_autoRow, p) || In(_autoSwitch, p))
            {
                Action<bool> h = AutoStartToggleRequested;
                if (h != null) h(!_autoStart);
                return;
            }
            if (In(_pauseRow, p) || In(_pauseSwitch, p))
            {
                Action<bool> h = PauseAllChanged;
                if (h != null) h(!_pauseAll);
                return;
            }
            for (int i = 0; i < _leadRects.Length; i++)
            {
                if (In(_leadRects[i], p))
                {
                    Action<int> h = LeadChanged;
                    if (h != null) h(LeadOptions[i]);
                    return;
                }
            }
        }
    }
}
