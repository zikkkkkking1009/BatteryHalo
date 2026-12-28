using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MyFinderBattery
{
    // 现代深色托盘右键菜单渲染器，与液态玻璃视觉风格统一
    public class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color BgColor = Color.FromArgb(255, 31, 31, 38);
        private static readonly Color BorderColor = Color.FromArgb(255, 58, 58, 70);
        private static readonly Color HoverColor = Color.FromArgb(255, 56, 56, 70);
        private static readonly Color SepColor = Color.FromArgb(255, 54, 54, 66);
        private static readonly Color TextColor = Color.FromArgb(255, 240, 240, 246);
        private static readonly Color CheckBgColor = Color.FromArgb(65, 48, 209, 88);
        private static readonly Color CheckAccentColor = Color.FromArgb(255, 76, 224, 112);

        public ModernMenuRenderer() : base(new ModernColorTable())
        {
            RoundedEdges = true;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(BgColor))
            {
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (var p = new Pen(BorderColor, 1f))
            {
                e.Graphics.DrawRectangle(p, r);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
            using (var path = CreateRoundRect(rect, 5))
            using (var b = new SolidBrush(HoverColor))
            {
                g.FillPath(b, path);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? TextColor : Color.FromArgb(130, TextColor);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (var p = new Pen(SepColor, 1f))
            {
                e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(e.ImageRectangle.Left, e.ImageRectangle.Top + 1, 16, 16);
            using (var path = CreateRoundRect(box, 4))
            using (var b = new SolidBrush(CheckBgColor))
            {
                g.FillPath(b, path);
            }
            using (var p = new Pen(CheckAccentColor, 1.8f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, new Point[]
                {
                    new Point(box.Left + 4, box.Top + 8),
                    new Point(box.Left + 7, box.Top + 11),
                    new Point(box.Left + 12, box.Top + 5)
                });
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.FromArgb(180, TextColor);
            base.OnRenderArrow(e);
        }

        private static GraphicsPath CreateRoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Bottom > 0 ? r.X : 0, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private class ModernColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return BgColor; } }
            public override Color ImageMarginGradientBegin { get { return BgColor; } }
            public override Color ImageMarginGradientMiddle { get { return BgColor; } }
            public override Color ImageMarginGradientEnd { get { return BgColor; } }
            public override Color MenuBorder { get { return BorderColor; } }
            public override Color MenuItemBorder { get { return HoverColor; } }
            public override Color MenuItemSelected { get { return HoverColor; } }
            public override Color SeparatorDark { get { return SepColor; } }
            public override Color SeparatorLight { get { return SepColor; } }
        }
    }
}
