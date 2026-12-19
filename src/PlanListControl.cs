using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>左侧计划列表：标题、新建按钮、可滚动的计划卡片与空状态</summary>
    internal sealed class PlanListControl : Control
    {
        private const float ViewW = 680f;
        private const float CardW = 672f;
        private const float CardH = 92f;
        private const float CardGap = 12f;
        private const float ViewTop = 78f;
        private const float ViewH = 518f;
        private const float ViewBottom = ViewTop + ViewH;

        private readonly RectangleF _addRect = new RectangleF(540f, 2f, 132f, 42f);
        private RectangleF _emptyBtnRect;
        private bool _hasEmptyBtn;

        private AppConfig _config;
        private string _pendingPlanId = "";
        private DateTime _now = DateTime.Now;
        private float _scroll;
        private float _maxScroll;
        private string _signature = "";
        private string _staticSig = "";

        private bool _hoverAdd;
        private bool _hoverEmptyAdd;
        private int _hoverCard = -1;
        private int _hoverToggle = -1;
        private bool _hoverThumb;
        private bool _draggingThumb;
        private float _dragStartY;
        private float _dragStartScroll;

        public event Action AddRequested;
        public event Action<Plan> EditRequested;
        public event Action<Plan> ToggleRequested;

        public PlanListControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            TabStop = false;
        }

        public void Bind(AppConfig config)
        {
            _config = config;
            _signature = "";
            _staticSig = "";
            _pendingPlanId = "";
            _scroll = 0f;
            RefreshState(DateTime.Now);
        }

        public void RefreshState(DateTime now)
        {
            if (_config == null) return;
            string staticSig = BuildStaticSignature();
            string sig = staticSig + "|" + now.ToString("yyyyMMdd");
            if (sig == _signature) return;
            bool listChanged = staticSig != _staticSig;
            _staticSig = staticSig;
            _signature = sig;
            _now = now;
            UpdateScrollMetrics();
            if (listChanged && _hoverCard >= _config.Plans.Count)
            {
                _hoverCard = -1;
                _hoverToggle = -1;
            }
            Invalidate();
        }

        public void SetPending(string planId)
        {
            string id = planId ?? "";
            if (id == _pendingPlanId) return;
            _pendingPlanId = id;
            RefreshState(_now);
        }

        private string BuildStaticSignature()
        {
            if (_config == null) return "";
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append(_config.PauseAll ? "1" : "0");
            sb.Append(_pendingPlanId);
            foreach (Plan p in _config.Plans)
            {
                sb.Append('|').Append(p.Id).Append(p.Enabled ? '1' : '0').Append(p.Completed ? '1' : '0')
                  .Append(p.Kind).Append(p.Hour).Append(':').Append(p.Minute).Append(':').Append(p.DaysMask)
                  .Append(p.Date).Append(p.Name).Append((int)p.Action).Append(p.LastFiredKey);
            }
            return sb.ToString();
        }

        private void UpdateScrollMetrics()
        {
            int count = _config == null ? 0 : _config.Plans.Count;
            float contentH = count <= 0 ? 0f : count * CardH + (count - 1) * CardGap;
            _maxScroll = Math.Max(0f, contentH - ViewH);
            if (_scroll > _maxScroll) _scroll = _maxScroll;
            if (_scroll < 0f) _scroll = 0f;
        }

        private float ThumbHeight()
        {
            if (_maxScroll <= 0f) return 0f;
            int count = _config.Plans.Count;
            float contentH = count * CardH + (count - 1) * CardGap;
            float h = ViewH * (ViewH / contentH);
            return Math.Max(40f, h);
        }

        private RectangleF ThumbRect()
        {
            if (_maxScroll <= 0f) return RectangleF.Empty;
            float th = ThumbHeight();
            float travel = ViewH - th;
            float y = ViewTop + (_maxScroll <= 0f ? 0f : (_scroll / _maxScroll) * travel);
            return new RectangleF(674f, y, 4f, th);
        }

        private RectangleF ThumbHitRect()
        {
            RectangleF r = ThumbRect();
            if (r.IsEmpty) return RectangleF.Empty;
            return new RectangleF(666f, r.Y - 3f, 14f, r.Height + 6f);
        }

        private float CardTop(int index)
        {
            return ViewTop + index * (CardH + CardGap) - _scroll;
        }

        private int CardIndexAt(PointF p)
        {
            if (_config == null || _config.Plans.Count == 0) return -1;
            if (p.X < 0f || p.X > CardW || p.Y < ViewTop || p.Y > ViewBottom) return -1;
            float rel = p.Y - ViewTop + _scroll;
            int index = (int)Math.Floor(rel / (CardH + CardGap));
            if (index < 0 || index >= _config.Plans.Count) return -1;
            float inCard = rel - index * (CardH + CardGap);
            if (inCard > CardH) return -1;
            return index;
        }

        private static bool In(RectangleF r, PointF p)
        {
            return p.X >= r.X && p.X <= r.Right && p.Y >= r.Y && p.Y <= r.Bottom;
        }

        private static string TrimToWidth(Graphics g, string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (Theme.MeasureWidth(g, text, font) <= maxWidth) return text;
            string t = text;
            while (t.Length > 1)
            {
                t = t.Substring(0, t.Length - 1);
                if (Theme.MeasureWidth(g, t + "…", font) <= maxWidth)
                    return t + "…";
            }
            return "…";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);

            if (_config == null) return;
            int count = _config.Plans.Count;

            // 标题区
            using (Font titleFont = Theme.Ui(24f, FontStyle.Bold))
            {
                Theme.DrawText(g, "关机计划", titleFont, Theme.Text, new RectangleF(0f, 0f, 300f, 34f), Theme.SfLeft);
            }
            using (Font subFont = Theme.Ui(12.5f))
            {
                Theme.DrawText(g, BuildSubtitle(), subFont, Theme.TextSecondary, new RectangleF(0f, 33f, 500f, 22f), Theme.SfLeft);
            }

            // 新建计划按钮
            Theme.FillRounded(g, _hoverAdd ? Theme.AccentHover : Theme.Accent, _addRect, 21f);
            Theme.DrawPlus(g, _addRect.X + 24f, _addRect.Y + _addRect.Height / 2f, 6f, Theme.AccentInk, 2.2f);
            using (Font btnFont = Theme.Ui(13.5f, FontStyle.Bold))
            {
                Theme.DrawText(g, "新建计划", btnFont, Theme.AccentInk,
                    new RectangleF(_addRect.X + 38f, _addRect.Y, _addRect.Width - 46f, _addRect.Height), Theme.SfLeft);
            }

            if (count == 0)
            {
                DrawEmptyState(g);
            }
            else
            {
                GraphicsState state = g.Save();
                g.SetClip(new RectangleF(0f, ViewTop, ViewW, ViewH), CombineMode.Intersect);
                for (int i = 0; i < count; i++)
                {
                    float y = CardTop(i);
                    if (y + CardH < ViewTop - 1f) continue;
                    if (y > ViewBottom + 1f) break;
                    DrawCard(g, _config.Plans[i], i, y);
                }
                g.Restore(state);
                DrawScrollbar(g);
            }

            // 底部提示
            using (Font hintFont = Theme.Ui(12f))
            {
                Theme.DrawText(g, "右键托盘图标可退出", hintFont, Theme.TextMuted,
                    new RectangleF(0f, ViewBottom + 8f, ViewW, 20f), Theme.SfRight);
                Theme.DrawText(g, "点击计划可编辑 · 关闭窗口后继续在托盘运行", hintFont, Theme.TextMuted,
                    new RectangleF(0f, ViewBottom + 8f, ViewW, 20f), Theme.SfLeft);
            }
        }

        private string BuildSubtitle()
        {
            int enabled = 0, paused = 0, ended = 0, pending = 0;
            foreach (Plan p in _config.Plans)
            {
                if (!string.IsNullOrEmpty(_pendingPlanId) && p.Id == _pendingPlanId) pending++;
                else if (p.Completed) ended++;
                else if (p.Enabled) enabled++;
                else paused++;
            }
            if (_config.PauseAll)
            {
                string s = "全部计划已暂停";
                if (enabled > 0) s += " · " + enabled + " 个计划待恢复";
                return s;
            }
            if (_config.Plans.Count == 0) return "还没有计划，添加一个时间开始编排";
            if (pending > 0)
            {
                string ps = pending + " 个计划提醒中";
                if (enabled > 0) ps += " · " + enabled + " 个计划运行中";
                if (paused > 0) ps += " · " + paused + " 个已暂停";
                if (ended > 0) ps += " · " + ended + " 个已结束";
                return ps;
            }
            string text = enabled + " 个计划运行中";
            if (paused > 0) text += " · " + paused + " 个已暂停";
            if (ended > 0) text += " · " + ended + " 个已结束";
            return text;
        }

        private void DrawEmptyState(Graphics g)
        {
            RectangleF box = new RectangleF(0f, ViewTop, ViewW, ViewH);
            Theme.FillRounded(g, Theme.Surface, box, 20f);
            Theme.StrokeRounded(g, Theme.BorderSoft, 1f, box, 20f);

            float cx = ViewW / 2f;
            // 中央装饰：圆环 + 电源符号
            using (SolidBrush b = new SolidBrush(Theme.Surface2))
            {
                g.FillEllipse(b, cx - 50f, 102f, 100f, 100f);
            }
            using (Pen p = new Pen(Theme.Border, 1f))
            {
                g.DrawEllipse(p, cx - 62f, 90f, 124f, 124f);
                p.Color = Theme.Alpha(Theme.Accent, 70);
                g.DrawArc(p, cx - 44f, 108f, 88f, 88f, 200f, 70f);
            }
            Theme.DrawPower(g, cx, 156f, 21f, Theme.Accent, 4.2f);

            using (Font f1 = Theme.Ui(19f, FontStyle.Bold))
            {
                Theme.DrawText(g, "还没有关机计划", f1, Theme.Text, new RectangleF(cx - 250f, 226f, 500f, 32f), Theme.SfCenter);
            }
            using (Font f2 = Theme.Ui(13f))
            {
                Theme.DrawText(g, "选一个时间，到点后电脑会自动休息。", f2, Theme.TextSecondary,
                    new RectangleF(cx - 250f, 262f, 500f, 24f), Theme.SfCenter);
            }

            _emptyBtnRect = new RectangleF(cx - 84f, 310f, 168f, 42f);
            _hasEmptyBtn = true;
            Theme.FillRounded(g, _hoverEmptyAdd ? Theme.AccentHover : Theme.Accent, _emptyBtnRect, 21f);
            Theme.DrawPlus(g, _emptyBtnRect.X + 28f, _emptyBtnRect.Y + 21f, 5.5f, Theme.AccentInk, 2.2f);
            using (Font f3 = Theme.Ui(13.5f, FontStyle.Bold))
            {
                Theme.DrawText(g, "新建第一个计划", f3, Theme.AccentInk,
                    new RectangleF(_emptyBtnRect.X + 42f, _emptyBtnRect.Y, _emptyBtnRect.Width - 50f, 42f), Theme.SfLeft);
            }
            using (Font f4 = Theme.Ui(12f))
            {
                Theme.DrawText(g, "支持每天、工作日、自定义星期与仅一次", f4, Theme.TextMuted,
                    new RectangleF(cx - 250f, 368f, 500f, 22f), Theme.SfCenter);
            }
        }

        private void DrawCard(Graphics g, Plan p, int index, float y)
        {
            bool hovered = (_hoverCard == index);
            bool pending = !string.IsNullOrEmpty(_pendingPlanId) && p.Id == _pendingPlanId;
            RectangleF card = new RectangleF(0f, y, CardW, CardH);

            Theme.FillRounded(g, hovered ? Theme.SurfaceHover : Theme.Surface, card, 16f);
            Color border = pending ? Theme.Alpha(Theme.Accent, 170) : (hovered ? Theme.BorderStrong : Theme.Border);
            Theme.StrokeRounded(g, border, pending ? 1.4f : 1f, card, 16f);

            // 左侧时间
            bool dim = !p.Enabled && !pending;
            Color timeColor = pending ? Theme.Accent : (dim ? Theme.TextMuted : Theme.Text);
            using (Font timeFont = Theme.Num(34f, FontStyle.Bold))
            {
                string time = p.Hour.ToString("00") + ":" + p.Minute.ToString("00");
                Theme.DrawText(g, time, timeFont, timeColor, new RectangleF(14f, y + 20f, 112f, 52f), Theme.SfCenter);
            }
            using (Pen sep = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(sep, 142f, y + 24f, 142f, y + 68f);
            }

            // 标题与执行动作标签
            using (Font titleFont = Theme.Ui(15.5f, FontStyle.Bold))
            using (Font badgeFont = Theme.Ui(11f, FontStyle.Bold))
            {
                bool hasCustomName = !string.IsNullOrEmpty(p.Name);
                string title = hasCustomName ? p.Name : Texts.PlanDefaultTitle(p.Action);
                float titleMax = 424f;
                string badgeText = Texts.ActionVerb(p.Action);
                float badgeW = Theme.MeasureWidth(g, badgeText, badgeFont) + 16f;
                if (hasCustomName) titleMax -= badgeW + 8f;
                title = TrimToWidth(g, title, titleFont, titleMax);
                Theme.DrawText(g, title, titleFont, dim ? Theme.TextSecondary : Theme.Text,
                    new RectangleF(164f, y + 15f, 430f, 26f), Theme.SfLeft);

                if (hasCustomName)
                {
                    float tw = Theme.MeasureWidth(g, title, titleFont);
                    RectangleF badge = new RectangleF(164f + tw + 9f, y + 18f, badgeW, 20f);
                    Color badgeBg = p.Action == PlanAction.Restart ? Color.FromArgb(54, 39, 24) : Theme.AccentSoft;
                    Color badgeFg = p.Action == PlanAction.Restart ? Theme.Warn : Theme.Accent;
                    if (dim)
                    {
                        badgeBg = Theme.Surface2;
                        badgeFg = Theme.TextMuted;
                    }
                    Theme.FillRounded(g, badgeBg, badge, 6f);
                    Theme.DrawText(g, badgeText, badgeFont, badgeFg, badge, Theme.SfCenter);
                }
            }

            // 说明行
            using (Font metaFont = Theme.Ui(12.5f))
            {
                string meta = BuildCardMeta(p, pending);
                Color metaColor = pending ? Theme.Accent : (p.Enabled && !_config.PauseAll && !p.Completed ? Theme.TextSecondary : Theme.TextMuted);
                meta = TrimToWidth(g, meta, metaFont, 418f);
                Theme.DrawText(g, meta, metaFont, metaColor, new RectangleF(164f, y + 46f, 430f, 24f), Theme.SfLeft);
            }

            // 右侧开关、提醒状态或已结束标签
            if (pending)
            {
                RectangleF chip = new RectangleF(CardW - 24f - 68f, y + 34f, 68f, 24f);
                Theme.FillRounded(g, Theme.AccentSoft, chip, 12f);
                using (Font chipFont = Theme.Ui(11.5f, FontStyle.Bold))
                {
                    Theme.DrawText(g, "提醒中", chipFont, Theme.Accent, chip, Theme.SfCenter);
                }
            }
            else if (p.Completed)
            {
                RectangleF chip = new RectangleF(CardW - 24f - 62f, y + 34f, 62f, 24f);
                Theme.FillRounded(g, Theme.Surface2, chip, 12f);
                using (Font chipFont = Theme.Ui(11.5f))
                {
                    Theme.DrawText(g, "已结束", chipFont, Theme.TextMuted, chip, Theme.SfCenter);
                }
            }
            else
            {
                RectangleF sw = new RectangleF(CardW - 24f - 46f, y + 33f, 46f, 26f);
                Theme.DrawSwitch(g, sw, p.Enabled, _hoverToggle == index, true);
            }
        }

        private string BuildCardMeta(Plan p, bool pending)
        {
            string repeat = Texts.RepeatShort(p);
            if (pending) return repeat + " · 即将执行";
            if (p.Completed) return repeat;
            if (!p.Enabled) return repeat + " · 已暂停";
            if (_config.PauseAll) return repeat + " · 已暂停";
            DateTime? next = ScheduleMath.FindOccurrence(p, _now, false);
            if (next.HasValue)
            {
                if (p.Kind == RepeatKind.Once) return repeat + " · " + next.Value.ToString("HH:mm");
                return repeat + " · 下次 " + Texts.RelativeDay(next.Value.Date, _now) + " " + next.Value.ToString("HH:mm");
            }
            if (p.Kind == RepeatKind.Once) return repeat + " · 已结束";
            return repeat + " · 未设置重复日";
        }

        private void DrawScrollbar(Graphics g)
        {
            if (_maxScroll <= 0f) return;
            RectangleF track = new RectangleF(675f, ViewTop, 3f, ViewH);
            Theme.FillRounded(g, Theme.BorderSoft, track, 1.5f);
            RectangleF thumb = ThumbRect();
            Color c = (_hoverThumb || _draggingThumb) ? Theme.Accent : Theme.BorderStrong;
            Theme.FillRounded(g, c, new RectangleF(thumb.X, thumb.Y, 4f, thumb.Height), 2f);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Focus();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);

            bool oldHoverAdd = _hoverAdd, oldHoverEmpty = _hoverEmptyAdd, oldHoverThumb = _hoverThumb;
            int oldCard = _hoverCard, oldToggle = _hoverToggle;

            if (_draggingThumb)
            {
                float dy = p.Y - _dragStartY;
                float th = ThumbHeight();
                float travel = Math.Max(1f, ViewH - th);
                _scroll = Clamp(_dragStartScroll + dy * (_maxScroll / travel), 0f, _maxScroll);
                _hoverThumb = true;
                Invalidate();
                return;
            }

            _hoverAdd = In(_addRect, p);
            _hoverEmptyAdd = false;
            _hoverCard = -1;
            _hoverToggle = -1;
            _hoverThumb = false;

            if (_config != null && _config.Plans.Count == 0)
            {
                _hoverEmptyAdd = _hasEmptyBtn && In(_emptyBtnRect, p);
            }
            else if (_maxScroll > 0f && In(ThumbHitRect(), p))
            {
                _hoverThumb = true;
            }
            else
            {
                int idx = CardIndexAt(p);
                if (idx >= 0)
                {
                    _hoverCard = idx;
                    Plan plan = _config.Plans[idx];
                    if (!plan.Completed)
                    {
                        float y = CardTop(idx);
                        RectangleF toggleHit = new RectangleF(CardW - 24f - 54f, y + 27f, 66f, 38f);
                        if (In(toggleHit, p)) _hoverToggle = idx;
                    }
                }
            }

            if (oldHoverAdd != _hoverAdd || oldHoverEmpty != _hoverEmptyAdd || oldHoverThumb != _hoverThumb ||
                oldCard != _hoverCard || oldToggle != _hoverToggle)
            {
                UpdateCursor(p);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_draggingThumb) return;
            bool changed = _hoverAdd || _hoverEmptyAdd || _hoverThumb || _hoverCard >= 0 || _hoverToggle >= 0;
            _hoverAdd = false;
            _hoverEmptyAdd = false;
            _hoverThumb = false;
            _hoverCard = -1;
            _hoverToggle = -1;
            Cursor = Cursors.Default;
            if (changed) Invalidate();
        }

        private void UpdateCursor(PointF p)
        {
            bool hand = _hoverAdd || _hoverEmptyAdd || _hoverCard >= 0 || _hoverThumb;
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _config == null) return;
            PointF p = new PointF(e.X / Theme.Scale, e.Y / Theme.Scale);

            if (_maxScroll > 0f && In(ThumbHitRect(), p))
            {
                _draggingThumb = true;
                _dragStartY = p.Y;
                _dragStartScroll = _scroll;
                Capture = true;
                Invalidate();
                return;
            }

            if (In(_addRect, p))
            {
                Action h = AddRequested;
                if (h != null) h();
                return;
            }

            if (_config.Plans.Count == 0)
            {
                if (_hasEmptyBtn && In(_emptyBtnRect, p))
                {
                    Action h = AddRequested;
                    if (h != null) h();
                }
                return;
            }

            // 点击滚动条轨道：把滑块移动到点击位置
            if (_maxScroll > 0f && p.X >= 666f && p.X <= 680f && p.Y >= ViewTop && p.Y <= ViewBottom)
            {
                float th = ThumbHeight();
                float travel = Math.Max(1f, ViewH - th);
                float targetThumbTop = p.Y - ViewTop - th / 2f;
                _scroll = Clamp(targetThumbTop / travel * _maxScroll, 0f, _maxScroll);
                Invalidate();
                return;
            }

            int idx = CardIndexAt(p);
            if (idx >= 0)
            {
                Plan plan = _config.Plans[idx];
                float y = CardTop(idx);
                RectangleF toggleHit = new RectangleF(CardW - 24f - 54f, y + 27f, 66f, 38f);
                if (!plan.Completed && In(toggleHit, p))
                {
                    Action<Plan> h = ToggleRequested;
                    if (h != null) h(plan);
                }
                else
                {
                    Action<Plan> h = EditRequested;
                    if (h != null) h(plan);
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingThumb)
            {
                _draggingThumb = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_maxScroll <= 0f) return;
            float step = (e.Delta / 120f) * 68f;
            _scroll = Clamp(_scroll - step, 0f, _maxScroll);
            Invalidate();
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
