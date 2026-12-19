using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GuiShi
{
    internal enum HeroMode
    {
        Empty = 0,
        Paused = 1,
        Upcoming = 2,
        Pending = 3,
        NoActive = 4
    }

    /// <summary>右侧“下一次执行”主卡片</summary>
    internal sealed class HeroPanel : Control
    {
        private const float W = 364f;
        private const float H = 284f;

        private HeroMode _mode = HeroMode.Empty;
        private Plan _plan;
        private bool _hasOccurrence;
        private DateTime _occ;
        private DateTime _now = DateTime.Now;
        private long _remaining;
        private string _sig = "";

        public HeroPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        public void UpdateState(HeroMode mode, Plan plan, bool hasOccurrence, DateTime occurrence, DateTime now, long remainingSeconds)
        {
            string sig = (int)mode + "|" +
                         (plan == null ? "" : plan.Id + "|" + plan.Name + "|" + (int)plan.Action + "|" + plan.Hour + ":" + plan.Minute) + "|" +
                         (hasOccurrence ? occurrence.ToString("yyyyMMddHHmm") : "") + "|" +
                         remainingSeconds + "|" + now.ToString("yyyyMMdd");
            if (sig == _sig) return;
            _sig = sig;
            _mode = mode;
            _plan = plan;
            _hasOccurrence = hasOccurrence;
            _occ = occurrence;
            _now = now;
            _remaining = remainingSeconds;
            Invalidate();
        }

        private static string TrimToWidth(Graphics g, string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (Theme.MeasureWidth(g, text, font) <= maxWidth) return text;
            string t = text;
            while (t.Length > 1)
            {
                t = t.Substring(0, t.Length - 1);
                if (Theme.MeasureWidth(g, t + "…", font) <= maxWidth) return t + "…";
            }
            return "…";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);

            RectangleF rect = new RectangleF(0f, 0f, W, H);
            using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0f, 0f), new PointF(W, H),
                       Color.FromArgb(28, 61, 51), Color.FromArgb(14, 32, 27)))
            using (GraphicsPath clip = Theme.RoundRect(rect, 20f))
            {
                g.FillPath(bg, clip);
                GraphicsState st = g.Save();
                g.SetClip(clip, CombineMode.Intersect);
                using (GraphicsPath glowPath = new GraphicsPath())
                {
                    glowPath.AddEllipse(168f, -128f, 300f, 300f);
                    using (PathGradientBrush glow = new PathGradientBrush(glowPath))
                    {
                        glow.CenterColor = Color.FromArgb(34, Theme.Accent);
                        glow.SurroundColors = new Color[] { Color.FromArgb(0, Theme.Accent) };
                        glow.FocusScales = new PointF(0.22f, 0.22f);
                        g.FillPath(glow, glowPath);
                    }
                }
                g.Restore(st);
            }
            Theme.StrokeRounded(g, Color.FromArgb(48, 84, 72), 1f, rect, 20f);

            // 背景装饰：同心圆与电源符号
            float rx = 304f, ry = 112f;
            using (Pen ring = new Pen(Color.FromArgb(26, Theme.Accent), 1.2f))
            {
                g.DrawEllipse(ring, rx - 84f, ry - 84f, 168f, 168f);
            }
            using (Pen ring2 = new Pen(Color.FromArgb(46, 242, 246, 241), 1f))
            {
                g.DrawEllipse(ring2, rx - 62f, ry - 62f, 124f, 124f);
            }
            Theme.DrawPower(g, rx, ry, 24f, Color.FromArgb(62, Theme.Accent), 5f);

            // 顶部标签
            Color dotColor = _mode == HeroMode.Pending ? Theme.Accent : (_mode == HeroMode.Paused ? Theme.Warn : Theme.Accent);
            if (_mode == HeroMode.Empty || _mode == HeroMode.NoActive) dotColor = Theme.TextMuted;
            using (SolidBrush db = new SolidBrush(dotColor))
            {
                g.FillEllipse(db, 29f, 29f, 8f, 8f);
            }
            using (Font labelFont = Theme.Ui(13f))
            {
                string label = _mode == HeroMode.Pending ? "即将执行" : ((_mode == HeroMode.Empty || _mode == HeroMode.NoActive) ? "计划状态" : "下一次执行");
                Theme.DrawText(g, label, labelFont, _mode == HeroMode.Pending ? Theme.Accent : Theme.TextSecondary,
                    new RectangleF(45f, 21f, 180f, 24f), Theme.SfLeft);
            }

            // 日期胶囊
            if (_hasOccurrence && _mode != HeroMode.Empty && _mode != HeroMode.NoActive)
            {
                using (Font chipFont = Theme.Ui(12f, FontStyle.Bold))
                {
                    string rel = Texts.RelativeDay(_occ.Date, _now);
                    float cw = Theme.MeasureWidth(g, rel, chipFont) + 22f;
                    RectangleF chip = new RectangleF(W - 24f - cw, 19f, cw, 26f);
                    if (_mode == HeroMode.Pending)
                    {
                        Theme.FillRounded(g, Theme.Accent, chip, 13f);
                        Theme.DrawText(g, rel, chipFont, Theme.AccentInk, chip, Theme.SfCenter);
                    }
                    else
                    {
                        Theme.FillRounded(g, Color.FromArgb(30, 242, 246, 241), chip, 13f);
                        Theme.DrawText(g, rel, chipFont, _mode == HeroMode.Paused ? Theme.TextSecondary : Theme.Text, chip, Theme.SfCenter);
                    }
                }
            }

            // 大号时间（无计划时显示“暂无”）
            bool showTime = _hasOccurrence && _mode != HeroMode.Empty && _mode != HeroMode.NoActive;
            if (showTime)
            {
                string timeText = _occ.Hour.ToString("00") + ":" + _occ.Minute.ToString("00");
                Color timeColor;
                if (_mode == HeroMode.Upcoming) timeColor = Theme.Text;
                else if (_mode == HeroMode.Pending) timeColor = Theme.Accent;
                else timeColor = Theme.TextSecondary;
                using (Font timeFont = Theme.Num(58f, FontStyle.Bold))
                {
                    Theme.DrawText(g, timeText, timeFont, timeColor, new RectangleF(26f, 52f, 280f, 78f), Theme.SfLeft);
                }
            }
            else
            {
                using (Font emptyFont = Theme.Ui(40f, FontStyle.Bold))
                {
                    Theme.DrawText(g, "暂无", emptyFont, Theme.TextMuted, new RectangleF(28f, 64f, 260f, 56f), Theme.SfLeft);
                }
            }

            // 动作标签与计划名称
            using (Font pillFont = Theme.Ui(12.5f, FontStyle.Bold))
            using (Font nameFont = Theme.Ui(14f, FontStyle.Bold))
            {
                if (_mode == HeroMode.Upcoming || _mode == HeroMode.Pending)
                {
                    string actionFull = _plan.Action == PlanAction.Restart ? "自动重启" : "自动关机";
                    float pw = Theme.MeasureWidth(g, actionFull, pillFont) + 22f;
                    RectangleF pill = new RectangleF(28f, 133f, pw, 25f);
                    Color bg2 = _plan.Action == PlanAction.Restart ? Color.FromArgb(58, 41, 24) : Theme.AccentSoft;
                    Color fg2 = _plan.Action == PlanAction.Restart ? Theme.Warn : Theme.Accent;
                    Theme.FillRounded(g, bg2, pill, 8f);
                    Theme.DrawText(g, actionFull, pillFont, fg2, pill, Theme.SfCenter);
                    if (!string.IsNullOrEmpty(_plan.Name))
                    {
                        float nx = pill.Right + 10f;
                        float maxW = W - 28f - nx;
                        string nm = TrimToWidth(g, _plan.Name, nameFont, maxW);
                        Theme.DrawText(g, nm, nameFont, Theme.Text, new RectangleF(nx, 132f, maxW + 2f, 28f), Theme.SfLeft);
                    }
                }
                else if (_mode == HeroMode.Paused)
                {
                    string full = "已暂停";
                    float pw = Theme.MeasureWidth(g, full, pillFont) + 22f;
                    RectangleF pill = new RectangleF(28f, 133f, pw, 25f);
                    Theme.FillRounded(g, Color.FromArgb(58, 41, 24), pill, 8f);
                    Theme.DrawText(g, full, pillFont, Theme.Warn, pill, Theme.SfCenter);
                }
                else
                {
                    string idle = _mode == HeroMode.NoActive ? "没有运行中的计划" : "还没有待执行的计划";
                    Theme.DrawText(g, idle, nameFont, Theme.TextSecondary, new RectangleF(28f, 132f, 300f, 28f), Theme.SfLeft);
                }
            }

            // 分隔线
            using (Pen line = new Pen(Color.FromArgb(30, 242, 246, 241), 1f))
            {
                g.DrawLine(line, 28f, 177f, W - 28f, 177f);
            }

            // 底部倒计时或提示
            if (_mode == HeroMode.Upcoming || _mode == HeroMode.Pending)
            {
                using (Font lab = Theme.Ui(12f))
                {
                    Theme.DrawText(g, "距离执行", lab, Theme.TextSecondary, new RectangleF(28f, 188f, 200f, 20f), Theme.SfLeft);
                }
                Theme.DrawCountdown(g, 28f, 213f, _remaining, Theme.Accent, Theme.TextSecondary, 25f, 12.5f);
            }
            else if (_mode == HeroMode.Paused)
            {
                using (Font f = Theme.Ui(13f, FontStyle.Bold))
                {
                    Theme.DrawText(g, "全部计划已暂停", f, Theme.Warn, new RectangleF(28f, 190f, 300f, 24f), Theme.SfLeft);
                }
                using (Font f2 = Theme.Ui(12.5f))
                {
                    Theme.DrawText(g, "在右侧偏好设置或托盘菜单中恢复", f2, Theme.TextSecondary, new RectangleF(28f, 218f, 310f, 22f), Theme.SfLeft);
                }
            }
            else if (_mode == HeroMode.NoActive)
            {
                using (Font f = Theme.Ui(13f, FontStyle.Bold))
                {
                    Theme.DrawText(g, "打开左侧计划开关", f, Theme.TextSecondary, new RectangleF(28f, 190f, 300f, 24f), Theme.SfLeft);
                }
                using (Font f2 = Theme.Ui(12.5f))
                {
                    Theme.DrawText(g, "也可以新建计划，到点前会弹出提醒", f2, Theme.TextMuted, new RectangleF(28f, 218f, 310f, 22f), Theme.SfLeft);
                }
            }
            else
            {
                using (Font f = Theme.Ui(13f, FontStyle.Bold))
                {
                    Theme.DrawText(g, "在左侧新建一个计划", f, Theme.TextSecondary, new RectangleF(28f, 190f, 300f, 24f), Theme.SfLeft);
                }
                using (Font f2 = Theme.Ui(12.5f))
                {
                    Theme.DrawText(g, "到点前会弹出提醒，可随时取消", f2, Theme.TextMuted, new RectangleF(28f, 218f, 310f, 22f), Theme.SfLeft);
                }
            }
        }
    }
}
