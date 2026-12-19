using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>
    /// 全局视觉规范：配色、字体缓存与自绘工具方法
    /// </summary>
    internal static class Theme
    {
        // 背景与表面
        public static readonly Color Bg = Color.FromArgb(11, 19, 17);
        public static readonly Color Surface = Color.FromArgb(18, 29, 26);
        public static readonly Color Surface2 = Color.FromArgb(24, 38, 34);
        public static readonly Color SurfaceHover = Color.FromArgb(29, 46, 41);
        public static readonly Color SurfaceActive = Color.FromArgb(34, 53, 47);
        public static readonly Color Border = Color.FromArgb(34, 52, 46);
        public static readonly Color BorderSoft = Color.FromArgb(27, 43, 38);
        public static readonly Color BorderStrong = Color.FromArgb(54, 82, 72);

        // 文字
        public static readonly Color Text = Color.FromArgb(242, 246, 241);
        public static readonly Color TextSecondary = Color.FromArgb(157, 178, 170);
        public static readonly Color TextMuted = Color.FromArgb(124, 147, 138);

        // 强调色
        public static readonly Color Accent = Color.FromArgb(200, 241, 105);
        public static readonly Color AccentHover = Color.FromArgb(214, 248, 131);
        public static readonly Color AccentPressed = Color.FromArgb(182, 224, 82);
        public static readonly Color AccentInk = Color.FromArgb(14, 27, 18);
        public static readonly Color AccentSoft = Color.FromArgb(31, 49, 36);
        public static readonly Color Warn = Color.FromArgb(255, 184, 107);
        public static readonly Color WarnInk = Color.FromArgb(38, 24, 8);
        public static readonly Color Danger = Color.FromArgb(255, 122, 110);
        public static readonly Color DangerSoft = Color.FromArgb(54, 30, 28);

        // 标题与窗口尺寸（逻辑像素，按 96 DPI 设计）
        public const string WindowTitle = "归时 · 定时关机";
        public const int FormW = 1120;
        public const int FormH = 740;
        public const int FormRadius = 14;

        public static readonly float Scale;

        static Theme()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                Scale = g.DpiX / 96f;
            }
        }

        public static int Px(float logical)
        {
            return (int)Math.Round(logical * Scale);
        }

        public static Rectangle Scaled(float x, float y, float w, float h)
        {
            return new Rectangle(Px(x), Px(y), Px(w), Px(h));
        }

        public static Color Alpha(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }

        /// <summary>界面中文字体（逻辑像素字号）</summary>
        public static Font Ui(float px, FontStyle style = FontStyle.Regular)
        {
            return GetFont("Microsoft YaHei UI", px, style);
        }

        /// <summary>数字与时间字体（Bahnschrift，逻辑像素字号）</summary>
        public static Font Num(float px, FontStyle style = FontStyle.Regular)
        {
            return GetFont("Bahnschrift", px, style);
        }

        private static Font GetFont(string family, float px, FontStyle style)
        {
            // 每次返回独立字体对象，由调用方通过 using 及时释放 GDI+ 资源
            return new Font(family, px, style, GraphicsUnit.Pixel);
        }

        // 排版用 StringFormat（UI 线程内复用）
        public static readonly StringFormat SfLeft = MakeFormat(StringAlignment.Near);
        public static readonly StringFormat SfCenter = MakeFormat(StringAlignment.Center);
        public static readonly StringFormat SfRight = MakeFormat(StringAlignment.Far);

        private static StringFormat MakeFormat(StringAlignment align)
        {
            StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
            sf.Alignment = align;
            sf.LineAlignment = StringAlignment.Center;
            sf.FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            sf.Trimming = StringTrimming.None;
            return sf;
        }

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(Scale, Scale);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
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

        public static void FillRounded(Graphics g, Color color, RectangleF r, float radius)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillPath(b, p);
            }
        }

        public static void FillRounded(Graphics g, Brush brush, RectangleF r, float radius)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            {
                g.FillPath(brush, p);
            }
        }

        public static void StrokeRounded(Graphics g, Color color, float width, RectangleF r, float radius)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, p);
            }
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect, StringFormat sf)
        {
            if (string.IsNullOrEmpty(text)) return;
            using (SolidBrush b = new SolidBrush(color))
            {
                g.DrawString(text, font, b, rect, sf);
            }
        }

        public static float MeasureWidth(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            return g.MeasureString(text, font, 10000, SfLeft).Width;
        }

        /// <summary>绘制圆头折线（箭头等）</summary>
        public static void DrawPolyline(Graphics g, Color color, float width, params PointF[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, pts);
            }
        }

        public static void DrawChevron(Graphics g, float cx, float cy, float halfW, float halfH, Color color, float width, int direction)
        {
            // direction: 0 上, 1 右, 2 下, 3 左
            PointF[] pts;
            if (direction == 0)
                pts = new PointF[] { new PointF(cx - halfW, cy + halfH), new PointF(cx, cy - halfH), new PointF(cx + halfW, cy + halfH) };
            else if (direction == 1)
                pts = new PointF[] { new PointF(cx - halfH, cy - halfW), new PointF(cx + halfH, cy), new PointF(cx - halfH, cy + halfW) };
            else if (direction == 2)
                pts = new PointF[] { new PointF(cx - halfW, cy - halfH), new PointF(cx, cy + halfH), new PointF(cx + halfW, cy - halfH) };
            else
                pts = new PointF[] { new PointF(cx + halfH, cy - halfW), new PointF(cx - halfH, cy), new PointF(cx + halfH, cy + halfW) };
            DrawPolyline(g, color, width, pts);
        }

        /// <summary>绘制电源符号（开口圆环 + 竖线）</summary>
        public static void DrawPower(Graphics g, float cx, float cy, float radius, Color color, float stroke)
        {
            using (Pen pen = new Pen(color, stroke))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, cx - radius, cy - radius, radius * 2f, radius * 2f, -55f, 290f);
                g.DrawLine(pen, cx, cy - radius * 1.12f, cx, cy - radius * 0.10f);
            }
        }

        public static void DrawPlus(Graphics g, float cx, float cy, float half, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - half, cy, cx + half, cy);
                g.DrawLine(pen, cx, cy - half, cx, cy + half);
            }
        }

        public static void DrawClose(Graphics g, float cx, float cy, float half, Color color, float width)
        {
            using (Pen pen = new Pen(color, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                g.DrawLine(pen, cx + half, cy - half, cx - half, cy + half);
            }
        }

        /// <summary>绘制日历图标</summary>
        public static void DrawCalendar(Graphics g, float cx, float cy, float size, Color color)
        {
            float w = size, h = size - 2f;
            RectangleF body = new RectangleF(cx - w / 2f, cy - h / 2f + 2f, w, h - 2f);
            using (Pen pen = new Pen(color, 1.6f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                using (GraphicsPath p = RoundRect(body, 3f)) g.DrawPath(pen, p);
                g.DrawLine(pen, body.X, body.Y + body.Height * 0.36f, body.Right, body.Y + body.Height * 0.36f);
                g.DrawLine(pen, body.X + w * 0.28f, body.Y - 3f, body.X + w * 0.28f, body.Y + 1.5f);
                g.DrawLine(pen, body.Right - w * 0.28f, body.Y - 3f, body.Right - w * 0.28f, body.Y + 1.5f);
            }
        }

        /// <summary>绘制胶囊形开关</summary>
        public static void DrawSwitch(Graphics g, RectangleF r, bool on, bool hover, bool enabled)
        {
            Color track;
            if (!enabled)
                track = Color.FromArgb(30, 43, 39);
            else if (on)
                track = hover ? AccentHover : Accent;
            else
                track = hover ? Color.FromArgb(52, 74, 66) : Color.FromArgb(40, 58, 53);

            FillRounded(g, track, r, r.Height / 2f);
            float pad = 3f;
            float knob = r.Height - pad * 2f;
            float kx = on ? r.Right - pad - knob : r.X + pad;
            Color knobColor = !enabled ? Color.FromArgb(92, 112, 103) : (on ? AccentInk : Color.FromArgb(165, 184, 176));
            using (SolidBrush kb = new SolidBrush(knobColor))
            {
                g.FillEllipse(kb, kx, r.Y + pad, knob, knob);
            }
        }

        /// <summary>把秒数格式化为倒计时分段（逻辑像素绘制）</summary>
        public static void DrawCountdown(Graphics g, float x, float y, long totalSeconds, Color digitColor, Color unitColor, float digitPx, float unitPx)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            long days = totalSeconds / 86400;
            long hours = (totalSeconds % 86400) / 3600;
            long minutes = (totalSeconds % 3600) / 60;
            long seconds = totalSeconds % 60;

            using (Font numFont = Num(digitPx, FontStyle.Regular))
            using (Font unitFont = Ui(unitPx))
            {
                float h = digitPx * 1.25f;
                float cy = y + h / 2f;
                float cx = x;

                if (days > 0)
                {
                    string ds = days.ToString("00");
                    float dw = MeasureWidth(g, ds, numFont);
                    DrawText(g, ds, numFont, digitColor, new RectangleF(cx, y, dw + 2, h), SfLeft);
                    cx += dw + 4;
                    DrawText(g, "天", unitFont, unitColor, new RectangleF(cx, cy - unitPx * 0.65f, unitPx + 2, unitPx * 1.4f), SfLeft);
                    cx += unitPx + 12;
                }
                if (days > 0 || hours > 0)
                {
                    string hs = hours.ToString("00");
                    float hw = MeasureWidth(g, hs, numFont);
                    DrawText(g, hs, numFont, digitColor, new RectangleF(cx, y, hw + 2, h), SfLeft);
                    cx += hw + 4;
                    DrawText(g, "时", unitFont, unitColor, new RectangleF(cx, cy - unitPx * 0.65f, unitPx + 2, unitPx * 1.4f), SfLeft);
                    cx += unitPx + 12;
                }
                string ms = minutes.ToString("00");
                float mw = MeasureWidth(g, ms, numFont);
                DrawText(g, ms, numFont, digitColor, new RectangleF(cx, y, mw + 2, h), SfLeft);
                cx += mw + 4;
                DrawText(g, "分", unitFont, unitColor, new RectangleF(cx, cy - unitPx * 0.65f, unitPx + 2, unitPx * 1.4f), SfLeft);
                cx += unitPx + 12;
                string ss = seconds.ToString("00");
                float sw = MeasureWidth(g, ss, numFont);
                DrawText(g, ss, numFont, digitColor, new RectangleF(cx, y, sw + 2, h), SfLeft);
                cx += sw + 4;
                DrawText(g, "秒", unitFont, unitColor, new RectangleF(cx, cy - unitPx * 0.65f, unitPx + 2, unitPx * 1.4f), SfLeft);
            }
        }
    }
}
