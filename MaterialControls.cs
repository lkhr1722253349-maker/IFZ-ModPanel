using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class ModPanel
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        int dark = 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
    }

    static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 1) { path.AddRectangle(bounds); return path; }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }



    sealed class HeroPanel : TableLayoutPanel
    {
        public double Unit { get; set; }
        protected override void OnPaintBackground(PaintEventArgs args)
        {
            var g = args.Graphics;
            g.Clear(Surface);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clip = Rounded(ClientRectangle, (int)(34 * Unit)))
            using (var fill = new SolidBrush(BackColor))
            {
                g.FillPath(fill, clip);
                var state = g.Save();
                g.SetClip(clip);
                var size = (int)(330 * Unit);
                using (var blue = new SolidBrush(Color.FromArgb(40, 54, 86)))
                    g.FillEllipse(blue, Width - size * 2 / 3, -size / 2, size, size);
                using (var gold = new SolidBrush(Color.FromArgb(58, 49, 47)))
                    g.FillEllipse(gold, -size * 3 / 4, Height - size * 2 / 3, size, size);
                using (var line = new Pen(Color.FromArgb(74, 94, 139), (float)(2 * Unit)))
                    g.DrawEllipse(line, Width - size * 3 / 4, -size * 2 / 5, size, size);
                g.Restore(state);
            }
        }
    }

    sealed class SidebarTitle : Label
    {
        protected override void OnPaint(PaintEventArgs args)
        {
            var line = new Rectangle(Padding.Left, 0,
                Math.Max(0, Width - Padding.Horizontal), Height);
            TextRenderer.DrawText(args.Graphics, Text, Font, line, ForeColor,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    sealed class MaterialRow : TableLayoutPanel
    {
        public Color Fill { get; set; }
        protected override void OnPaintBackground(PaintEventArgs args)
        {
            base.OnPaintBackground(args);
            if (Width < 2 || Height < 2) return;
            args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(ClientRectangle, (int)(14 * args.Graphics.DpiX / 96F)))
            using (var brush = new SolidBrush(Fill))
                args.Graphics.FillPath(brush, shape);
        }
    }

    sealed class MaterialButton : Button
    {
        bool hovered;
        public bool? DisclosureExpanded { get; set; }
        protected override void OnMouseEnter(EventArgs args)
        {
            base.OnMouseEnter(args);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs args)
        {
            base.OnMouseLeave(args);
            hovered = false;
            Invalidate();
        }

        string Icon()
        {
            switch (Text)
            {
                case "主页": return "\uE80F";
                case "MOD": return "\uE71D";
                case "存档": return "\uE8B7";
                case "设置": return "\uE713";
                case "启动游戏": return "\uE768";
                case "停止运行": return "\uE71A";
                default: return "";
            }
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            var graphics = args.Graphics;
            graphics.Clear(Parent is MaterialRow ? ((MaterialRow)Parent).Fill : Parent == null ? Surface : Parent.BackColor);
            if (Width < 4 || Height < 4) return;
            float scale = Font.Unit == GraphicsUnit.Pixel ? Font.Size / 14F : Font.SizeInPoints / 10.5F;
            int gap = (int)(7 * scale);
            int iconWidth = (int)(19 * scale);
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(bounds, Height / 2))
            using (var fill = new SolidBrush(BackColor))
            {
                graphics.FillPath(fill, shape);
                if (hovered || Focused && ShowFocusCues)
                    using (var highlight = new SolidBrush(Color.FromArgb(20, ForeColor)))
                        graphics.FillPath(highlight, shape);
                if (FlatAppearance.BorderSize > 0 || Focused && ShowFocusCues)
                    using (var outline = new Pen(Focused && ShowFocusCues ? Accent : FlatAppearance.BorderColor))
                        graphics.DrawPath(outline, shape);
            }

            if (DisclosureExpanded.HasValue)
            {
                var transform = graphics.Save();
                graphics.TranslateTransform(Width / 2F, Height / 2F);
                if (DisclosureExpanded.Value) graphics.RotateTransform(90);
                using (var pen = new Pen(ForeColor, Math.Max(1.5F, 1.8F * scale)) {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    graphics.DrawLines(pen, new[] {
                        new PointF(-3 * scale, -5 * scale), new PointF(2 * scale, 0),
                        new PointF(-3 * scale, 5 * scale)
                    });
                graphics.Restore(transform);
                return;
            }

            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            string icon = Icon();
            if (icon.Length == 0 && TextAlign != ContentAlignment.MiddleLeft)
            {
                TextRenderer.DrawText(graphics, Text, Font, Rectangle.Inflate(bounds, -gap, 0),
                    Enabled ? ForeColor : Color.Gray, flags | TextFormatFlags.HorizontalCenter);
                return;
            }
            int textWidth = TextRenderer.MeasureText(graphics, Text, Font, new Size(10000, Height), flags).Width;
            int left = TextAlign == ContentAlignment.MiddleLeft ? Padding.Left
                : Math.Max(gap, (Width - textWidth - (icon.Length == 0 ? 0 : iconWidth + gap)) / 2);
            if (icon.Length != 0)
            {
                using (var iconFont = new Font("Segoe MDL2 Assets", 16F * scale, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(graphics, icon, iconFont, new Rectangle(left, 0, iconWidth, Height), ForeColor, flags);
                left += iconWidth + gap;
            }
            TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left, 0, Math.Max(0, Width - left - gap), Height),
                Enabled ? ForeColor : Color.Gray, flags);
        }
    }
}














