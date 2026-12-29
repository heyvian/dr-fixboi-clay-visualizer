using System;
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Attributes;

namespace ClayVisualizer.Grasshopper;

internal sealed class LivePreviewAttributes(LiveClayPreviewComponent owner) : GH_ComponentAttributes(owner)
{
    private const float ThumbnailWidth = 176;
    private const float ThumbnailHeight = 108;
    private const float CaptionHeight = 19;
    private RectangleF componentBounds;
    private RectangleF card;

    protected override void Layout()
    {
        base.Layout();
        componentBounds = Bounds;
        card = new RectangleF(componentBounds.Right + 8, componentBounds.Top, ThumbnailWidth, ThumbnailHeight + CaptionHeight);
        Bounds = RectangleF.Union(componentBounds, card);
    }

    protected override void Render(GH_Canvas canvas, Graphics graphics, GH_CanvasChannel channel)
    {
        // Keep the built-in capsule, messages, and parameter grips at their standard size.
        var fullBounds = Bounds;
        Bounds = componentBounds;
        try
        {
            base.Render(canvas, graphics, channel);
        }
        finally
        {
            Bounds = fullBounds;
        }
        if (channel != GH_CanvasChannel.Objects) return;

        var tile = new RectangleF(card.X, card.Y, card.Width, ThumbnailHeight);
        var caption = new RectangleF(card.X, tile.Bottom, card.Width, CaptionHeight);
        using var tileBrush = new SolidBrush(Color.FromArgb(48, 36, 61));
        using var captionBrush = new SolidBrush(Color.FromArgb(230, 211, 249));
        using var border = new Pen(Selected ? Color.FromArgb(102, 55, 142) : Color.FromArgb(45, 31, 60));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.FillRectangle(tileBrush, tile);
        if (owner.Thumbnail is { } image)
        {
            float scale = Math.Min(tile.Width / image.Width, tile.Height / image.Height);
            float width = image.Width * scale;
            float height = image.Height * scale;
            graphics.DrawImage(image, new RectangleF(tile.X + (tile.Width - width) / 2, tile.Y + (tile.Height - height) / 2, width, height));
        }
        else
        {
            var text = RectangleF.Inflate(tile, -8, -5);
            graphics.DrawString(owner.PreviewStatus, GH_FontServer.Standard, Brushes.WhiteSmoke, text, centered);
        }

        graphics.FillRectangle(captionBrush, caption);
        string action = owner.CanOpen ? "Open interactive preview" : "Clay preview";
        graphics.DrawString(action, GH_FontServer.Standard, Brushes.Black, caption, centered);
        graphics.DrawRectangle(border, card.X, card.Y, card.Width, card.Height);
    }

    public override bool IsPickRegion(PointF point)
    {
        return card.Contains(point) || base.IsPickRegion(point);
    }

    public override GH_ObjectResponse RespondToMouseDown(GH_Canvas sender, GH_CanvasMouseEvent args)
    {
        if (args.Button == MouseButtons.Left && card.Contains(args.CanvasLocation) && owner.OpenInteractivePreview())
        {
            return GH_ObjectResponse.Handled;
        }

        return base.RespondToMouseDown(sender, args);
    }
}
