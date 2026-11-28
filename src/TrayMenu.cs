using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MooMint
{
    internal sealed class TrayMenu : ContextMenuStrip
    {
        private enum Glyph { Panel, Settings, Exit }
        private readonly Font menuFont;

        public TrayMenu(Action showPanel, Action settings, Action exit)
        {
            AutoSize = false;
            ShowImageMargin = false;
            ShowCheckMargin = false;
            Renderer = new MenuRenderer();
            menuFont = new Font("Microsoft YaHei UI", Math.Max(9.5f, SystemFonts.MenuFont.SizeInPoints));
            Font = menuFont;
            AddAction("展示面板", Glyph.Panel, showPanel);
            AddAction("设置", Glyph.Settings, settings);
            AddAction("退出", Glyph.Exit, exit);
            SizeRows();
        }

        private void AddAction(string label, Glyph glyph, Action action)
        {
            var item = new ToolStripMenuItem(label, null, delegate { action(); });
            item.Tag = glyph;
            item.AutoSize = false;
            Items.Add(item);
        }

        protected override void OnOpening(CancelEventArgs e)
        {
            SizeRows();
            base.OnOpening(e);
        }

        private void SizeRows()
        {
            float scale = DeviceDpi / 96f;
            Padding = new Padding((int)Math.Ceiling(5 * scale));
            var text = TextRenderer.MeasureText(Items[0].Text, Font);
            var size = new Size(Math.Max((int)(142 * scale), text.Width + (int)(57 * scale)),
                Math.Max((int)(34 * scale), text.Height + (int)(10 * scale)));
            foreach (ToolStripItem item in Items) item.Size = size;
            Size = new Size(size.Width + Padding.Horizontal, size.Height * Items.Count + Padding.Vertical);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && menuFont != null) menuFont.Dispose();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width < 4 || Height < 4) return;
            using (var path = Rounded(new RectangleF(0, 0, Width, Height), 11 * DeviceDpi / 96f))
                Region = new Region(path);
        }

        private static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private sealed class MenuRenderer : ToolStripRenderer
        {
            private static readonly Color Paper = Color.FromArgb(250, 250, 244);
            private static readonly Color Ink = Color.FromArgb(36, 66, 52);
            private static readonly Color Mint = Color.FromArgb(225, 238, 216);
            private static readonly Color Edge = Color.FromArgb(180, 196, 178);

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.Clear(SystemInformation.HighContrast ? SystemColors.Menu : Paper);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                float scale = e.ToolStrip.DeviceDpi / 96f;
                var rect = new RectangleF(.5f, .5f, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
                using (var outline = Rounded(rect, 11 * scale))
                using (var pen = new Pen(SystemInformation.HighContrast ? SystemColors.MenuText : Edge))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.DrawPath(pen, outline);
                }
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                var g = e.Graphics;
                float scale = e.ToolStrip.DeviceDpi / 96f;
                var state = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (e.Item.Selected)
                {
                    // DropDownMenu reserves space at the trailing edge even with the image margin off.
                    float inset = Math.Max(5 * scale, e.ToolStrip.ClientSize.Width - e.Item.Bounds.Right);
                    float left = Math.Max(0, inset - e.Item.Bounds.Left);
                    float right = Math.Min(e.Item.Width, e.ToolStrip.ClientSize.Width - inset - e.Item.Bounds.Left);
                    var rect = new RectangleF(left, 1, right - left, e.Item.Height - 2);
                    using (var path = Rounded(rect, 7 * scale))
                    using (var fill = new SolidBrush(SystemInformation.HighContrast ? SystemColors.Highlight : Mint))
                        g.FillPath(fill, path);
                }
                g.TranslateTransform(15 * scale, (e.Item.Height - 18 * scale) / 2);
                g.ScaleTransform(scale, scale);
                using (var line = new Pen(TextColor(e.Item), 1.45f))
                {
                    line.StartCap = line.EndCap = LineCap.Round;
                    line.LineJoin = LineJoin.Round;
                    switch ((Glyph)e.Item.Tag)
                    {
                        case Glyph.Panel:
                            using (var panel = Rounded(new RectangleF(1.5f, 3, 15, 12), 2))
                                g.DrawPath(line, panel);
                            g.DrawLine(line, 6, 3.5f, 6, 14.5f);
                            break;
                        case Glyph.Settings:
                            g.DrawLine(line, 2, 5, 8, 5);
                            g.DrawEllipse(line, 8, 2.5f, 5, 5);
                            g.DrawLine(line, 13, 5, 16, 5);
                            g.DrawLine(line, 2, 13, 4, 13);
                            g.DrawEllipse(line, 4, 10.5f, 5, 5);
                            g.DrawLine(line, 9, 13, 16, 13);
                            break;
                        case Glyph.Exit:
                            g.DrawLines(line, new[] { new PointF(8, 2.5f), new PointF(3, 2.5f), new PointF(3, 15.5f), new PointF(8, 15.5f) });
                            g.DrawLine(line, 7.5f, 9, 16, 9);
                            g.DrawLines(line, new[] { new PointF(12.5f, 5.5f), new PointF(16, 9), new PointF(12.5f, 12.5f) });
                            break;
                    }
                }
                g.Restore(state);
            }

            private static Color TextColor(ToolStripItem item)
            {
                if (!SystemInformation.HighContrast) return Ink;
                return item.Selected ? SystemColors.HighlightText : SystemColors.MenuText;
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                int left = (int)Math.Round(41 * e.ToolStrip.DeviceDpi / 96.0);
                var bounds = new Rectangle(left, 0, e.Item.Width - left - 3, e.Item.Height);
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, TextColor(e.Item),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }
    }
}
