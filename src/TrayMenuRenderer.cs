using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GuiShi
{
    /// <summary>托盘右键菜单的深色配色表</summary>
    internal sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface2; } }
        public override Color MenuBorder { get { return Theme.BorderStrong; } }
        public override Color MenuItemSelected { get { return Theme.SurfaceActive; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.SurfaceActive; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.SurfaceActive; } }
        public override Color MenuItemBorder { get { return Theme.SurfaceActive; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface2; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }

    /// <summary>托盘右键菜单自绘：圆角高亮、深色背景、退出项使用警示色</summary>
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer()
            : base(new DarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.Surface2))
            {
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen p = new Pen(Theme.BorderStrong, 1f))
            {
                e.Graphics.DrawRectangle(p, r);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected) return;
            bool danger = "danger".Equals(e.Item.Tag);
            Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
            Color c = danger ? Theme.DangerSoft : Theme.SurfaceActive;
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(r.X, r.Y, r.Width, r.Height), 7f))
            using (SolidBrush b = new SolidBrush(c))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(b, path);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            bool danger = "danger".Equals(e.Item.Tag);
            if (danger)
                e.TextColor = e.Item.Selected ? Color.FromArgb(255, 160, 150) : Theme.Danger;
            else
                e.TextColor = e.Item.Selected ? Theme.Text : Color.FromArgb(216, 227, 221);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (Pen p = new Pen(Theme.Border, 1f))
            {
                int y = e.Item.Height / 2;
                e.Graphics.DrawLine(p, 12, y, e.Item.Width - 12, y);
            }
        }
    }
}
