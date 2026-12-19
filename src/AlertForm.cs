using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>执行前倒计时提醒窗口：可取消本次，或立即执行</summary>
    internal sealed class AlertForm : Form
    {
        private const float W = 456f;
        private const float H = 212f;
        private const float Radius = 18f;

        private readonly Plan _plan;
        private readonly DateTime _occ;
        private readonly int _leadSeconds;
        private readonly Color _actionColor;
        private readonly Color _actionInk;

        private int _remaining;
        private bool _resolved;

        private readonly RectangleF _cancelRect = new RectangleF(210f, 154f, 98f, 38f);
        private readonly RectangleF _execRect = new RectangleF(318f, 154f, 112f, 38f);
        private readonly RectangleF _closeRect = new RectangleF(W - 20f - 28f, 16f, 28f, 28f);

        private bool _hoverCancel;
        private bool _hoverExec;
        private bool _hoverClose;

        public event EventHandler ExecuteRequested;
        public event EventHandler CancelRequested;

        public AlertForm(Plan plan, DateTime occurrence, int leadSeconds, Rectangle workingArea)
        {
            _plan = plan;
            _occ = occurrence;
            _leadSeconds = Math.Max(1, leadSeconds);
            _remaining = _leadSeconds;
            _actionColor = plan.Action == PlanAction.Restart ? Theme.Warn : Theme.Accent;
            _actionInk = plan.Action == PlanAction.Restart ? Theme.WarnInk : Theme.AccentInk;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Theme.Surface;
            Font = Theme.Ui(13f);
            Text = "归时 · 执行提醒";

            ClientSize = new Size(Theme.Px(W), Theme.Px(H));
            Region = new Region(Theme.RoundRect(new RectangleF(0f, 0f, ClientSize.Width, ClientSize.Height), Radius * Theme.Scale));
            Location = new Point(workingArea.Right - Theme.Px(24f) - Width, workingArea.Bottom - Theme.Px(24f) - Height);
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

        public bool IsResolved
        {
            get { return _resolved; }
        }

        public Plan Plan
        {
            get { return _plan; }
        }

        public DateTime Occurrence
        {
            get { return _occ; }
        }

        /// <summary>由主窗口的 500ms 定时器驱动更新倒计时；到点后触发立即执行</summary>
        public void UpdateCountdown(DateTime now)
        {
            if (_resolved) return;
            long secs = (long)Math.Ceiling((_occ - now).TotalSeconds);
            if (secs <= 0)
            {
                RequestExecute();
                return;
            }
            int r = secs > int.MaxValue ? int.MaxValue : (int)secs;
            if (r != _remaining)
            {
                _remaining = r;
                Invalidate();
            }
        }

        /// <summary>宿主静默关闭提醒（例如用户关闭了计划、暂停全部或退出程序）</summary>
        public void CancelSilently()
        {
            if (_resolved) return;
            _resolved = true;
            Close();
        }

        private void RequestExecute()
        {
            if (_resolved) return;
            _resolved = true;
            Close();
            EventHandler h = ExecuteRequested;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void RequestCancel()
        {
            if (_resolved) return;
            _resolved = true;
            Close();
            EventHandler h = CancelRequested;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_resolved && e.CloseReason == CloseReason.UserClosing)
            {
                // 例如 Alt+F4：按取消本次处理，绝不执行关机
                _resolved = true;
                base.OnFormClosing(e);
                EventHandler h = CancelRequested;
                if (h != null) h(this, EventArgs.Empty);
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                RequestCancel();
            }
        }

        private static bool In(RectangleF r, PointF p)
        {
            return p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        }

        private PointF ToLogical(MouseEventArgs e)
        {
            return new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = ToLogical(e);
            bool hc = In(_cancelRect, p), he = In(_execRect, p), hx = In(_closeRect, p);
            if (hc != _hoverCancel || he != _hoverExec || hx != _hoverClose)
            {
                _hoverCancel = hc;
                _hoverExec = he;
                _hoverClose = hx;
                Cursor = (hc || he || hx) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_hoverCancel && !_hoverExec && !_hoverClose) return;
            _hoverCancel = false;
            _hoverExec = false;
            _hoverClose = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = ToLogical(e);
            if (In(_cancelRect, p)) { RequestCancel(); return; }
            if (In(_execRect, p)) { RequestExecute(); return; }
            if (In(_closeRect, p)) { RequestCancel(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            Theme.Prepare(g);

            RectangleF rect = new RectangleF(0f, 0f, W, H);
            Theme.FillRounded(g, Theme.Surface, rect, Radius);
            Theme.StrokeRounded(g, Theme.Alpha(_actionColor, 130), 1.2f, rect, Radius);

            // 图标与标题
            using (SolidBrush ib = new SolidBrush(Theme.Alpha(_actionColor, 30)))
            {
                g.FillEllipse(ib, 26f, 22f, 44f, 44f);
            }
            Theme.DrawPower(g, 48f, 44f, 11f, _actionColor, 2.8f);

            using (Font titleFont = Theme.Ui(18f, FontStyle.Bold))
            {
                Theme.DrawText(g, Texts.AlertTitle(_plan.Action), titleFont, Theme.Text, new RectangleF(84f, 19f, 310f, 28f), Theme.SfLeft);
            }
            using (Font subFont = Theme.Ui(12.5f))
            {
                string sub = "计划时间 " + _occ.Hour.ToString("00") + ":" + _occ.Minute.ToString("00");
                if (!string.IsNullOrEmpty(_plan.Name)) sub = _plan.Name + " · " + sub;
                Theme.DrawText(g, sub, subFont, Theme.TextSecondary, new RectangleF(84f, 47f, 312f, 20f), Theme.SfLeft);
            }

            // 关闭按钮（按取消本次处理）
            if (_hoverClose)
            {
                Theme.FillRounded(g, Theme.Surface2, _closeRect, 8f);
            }
            Theme.DrawClose(g, _closeRect.X + _closeRect.Width / 2f, _closeRect.Y + _closeRect.Height / 2f, 5f, _hoverClose ? Theme.Text : Theme.TextSecondary, 1.8f);

            // 倒计时
            long secs = Math.Max(0L, (long)_remaining);
            string clock = (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00");
            using (Font small = Theme.Ui(13f))
            using (Font num = Theme.Num(38f, FontStyle.Bold))
            {
                Theme.DrawText(g, "将在", small, Theme.TextSecondary, new RectangleF(26f, 84f, 42f, 42f), Theme.SfLeft);
                Theme.DrawText(g, clock, num, _actionColor, new RectangleF(66f, 80f, 110f, 48f), Theme.SfLeft);
                Theme.DrawText(g, "后执行", small, Theme.TextSecondary, new RectangleF(172f, 84f, 80f, 42f), Theme.SfLeft);
            }

            // 进度条（随剩余时间收缩）
            RectangleF track = new RectangleF(26f, 137f, W - 52f, 4f);
            Theme.FillRounded(g, Theme.Surface2, track, 2f);
            float ratio = (float)_remaining / _leadSeconds;
            if (ratio < 0f) ratio = 0f;
            if (ratio > 1f) ratio = 1f;
            float fw = track.Width * ratio;
            if (fw > 0.5f)
            {
                Theme.FillRounded(g, _actionColor, new RectangleF(track.X, track.Y, Math.Max(4f, fw), track.Height), 2f);
            }

            // 按钮
            using (Font btnFont = Theme.Ui(13f, FontStyle.Bold))
            {
                Color cancelBg = _hoverCancel ? Theme.SurfaceHover : Theme.Surface2;
                Theme.FillRounded(g, cancelBg, _cancelRect, 12f);
                Theme.StrokeRounded(g, _hoverCancel ? Theme.BorderStrong : Theme.Border, 1f, _cancelRect, 12f);
                Theme.DrawText(g, "取消本次", btnFont, Theme.Text, _cancelRect, Theme.SfCenter);

                Color execBg = _hoverExec ? (_plan.Action == PlanAction.Restart ? Color.FromArgb(255, 198, 132) : Theme.AccentHover) : _actionColor;
                Theme.FillRounded(g, execBg, _execRect, 12f);
                Theme.DrawText(g, Texts.ExecuteNowText(_plan.Action), btnFont, _actionInk, _execRect, Theme.SfCenter);
            }
        }
    }
}
