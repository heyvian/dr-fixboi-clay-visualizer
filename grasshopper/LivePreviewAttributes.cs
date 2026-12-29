using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Attributes;

namespace ClayVisualizer.Grasshopper;

internal sealed class LivePreviewAttributes(LiveClayPreviewComponent owner) : GH_ComponentAttributes(owner)
{
    private const float CaptionHeight = 25;
    private const float HandleSize = 18;
    private RectangleF componentBounds;
    private RectangleF card;
    private RectangleF tile;
    private RectangleF openButton;
    private RectangleF resizeHandle;
    private PointF resizeStart;
    private Point orbitStart;
    private Size sizeAtStart;
    private DragMode drag;

    private enum DragMode { None, Resize, Orbit, Open }

    protected override void Layout()
    {
        base.Layout();
        componentBounds = Bounds;
        var size = owner.ThumbnailSize;
        card = new RectangleF(componentBounds.Right + 8, componentBounds.Top, size.Width, size.Height + CaptionHeight);
        tile = new RectangleF(card.X, card.Y, size.Width, size.Height);
        openButton = new RectangleF(card.X + (card.Width - HandleSize - 108) / 2, tile.Bottom + 3, 108, CaptionHeight - 6);
        resizeHandle = new RectangleF(card.Right - HandleSize, tile.Bottom, HandleSize, CaptionHeight);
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

        owner.RequestThumbnailPixels(canvas.Viewport.Zoom);
        var caption = new RectangleF(card.X, tile.Bottom, card.Width, CaptionHeight);
        using var tileBrush = new SolidBrush(Color.FromArgb(48, 36, 61));
        using var captionBrush = new SolidBrush(Color.FromArgb(226, 208, 244));
        var buttonColor = drag switch
        {
            DragMode.Open => Color.FromArgb(211, 182, 235),
            _ when owner.CanOpen => Color.FromArgb(250, 240, 255),
            _ => Color.FromArgb(235, 222, 243)
        };
        using var buttonBrush = new SolidBrush(buttonColor);
        using var buttonBorder = new Pen(owner.CanOpen ? Color.FromArgb(102, 55, 142) : Color.FromArgb(172, 150, 188));
        using var border = new Pen(Selected ? Color.FromArgb(102, 55, 142) : Color.FromArgb(45, 31, 60));
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.FillRectangle(tileBrush, tile);
        if (owner.Thumbnail is { } image)
        {
            float scale = Math.Min(tile.Width / image.Width, tile.Height / image.Height);
            float width = image.Width * scale;
            float height = image.Height * scale;
            var imageBounds = new RectangleF(tile.X + (tile.Width - width) / 2, tile.Y + (tile.Height - height) / 2, width, height);
            var graphicsState = graphics.Save();
            try
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(image, imageBounds);
            }
            finally
            {
                graphics.Restore(graphicsState);
            }
        }
        else
        {
            var text = RectangleF.Inflate(tile, -8, -5);
            graphics.DrawString(owner.PreviewStatus, GH_FontServer.Standard, Brushes.WhiteSmoke, text, centered);
        }

        graphics.FillRectangle(captionBrush, caption);
        graphics.FillRectangle(buttonBrush, openButton);
        graphics.DrawRectangle(buttonBorder, openButton.X, openButton.Y, openButton.Width, openButton.Height);
        graphics.DrawString("Open full preview", GH_FontServer.Standard,
            owner.CanOpen ? Brushes.Black : Brushes.DimGray, openButton, centered);
        graphics.DrawRectangle(border, card.X, card.Y, card.Width, card.Height);
        for (int inset = 3; inset <= 9; inset += 3)
        {
            graphics.DrawLine(border, card.Right - inset - 2, card.Bottom - 3, card.Right - 2, card.Bottom - inset - 3);
        }
    }

    public override bool IsPickRegion(PointF point)
    {
        return card.Contains(point) || base.IsPickRegion(point);
    }

    public override GH_ObjectResponse RespondToMouseDown(GH_Canvas sender, GH_CanvasMouseEvent args)
    {
        if (args.Button != MouseButtons.Left) return base.RespondToMouseDown(sender, args);

        if (resizeHandle.Contains(args.CanvasLocation))
        {
            owner.RecordUndoEvent("Resize clay preview");
            resizeStart = args.CanvasLocation;
            sizeAtStart = owner.ThumbnailSize;
            drag = DragMode.Resize;
            sender.Cursor = Cursors.SizeNWSE;
            return GH_ObjectResponse.Capture;
        }
        if (openButton.Contains(args.CanvasLocation) && owner.CanOpen)
        {
            drag = DragMode.Open;
            sender.Invalidate();
            return GH_ObjectResponse.Capture;
        }
        if (tile.Contains(args.CanvasLocation) && owner.Thumbnail != null)
        {
            orbitStart = args.ControlLocation;
            drag = DragMode.Orbit;
            sender.Cursor = Cursors.Hand;
            return GH_ObjectResponse.Capture;
        }

        return base.RespondToMouseDown(sender, args);
    }

    public override GH_ObjectResponse RespondToMouseMove(GH_Canvas sender, GH_CanvasMouseEvent args)
    {
        switch (drag)
        {
            case DragMode.Resize:
                var location = args.CanvasLocation;
                owner.ResizeThumbnail(sizeAtStart.Width + (int)Math.Round(location.X - resizeStart.X),
                    sizeAtStart.Height + (int)Math.Round(location.Y - resizeStart.Y));
                sender.Invalidate();
                break;
            case DragMode.Orbit:
                var pointer = args.ControlLocation;
                owner.OrbitThumbnail((orbitStart.X - pointer.X) * 0.008, (orbitStart.Y - pointer.Y) * 0.008);
                orbitStart = pointer;
                break;
            case DragMode.None:
                return base.RespondToMouseMove(sender, args);
        }
        return GH_ObjectResponse.Handled;
    }

    public override GH_ObjectResponse RespondToMouseUp(GH_Canvas sender, GH_CanvasMouseEvent args)
    {
        if (drag == DragMode.None) return base.RespondToMouseUp(sender, args);

        var completed = drag;
        drag = DragMode.None;
        sender.Cursor = Cursors.Default;
        if (completed == DragMode.Resize && sizeAtStart != owner.ThumbnailSize) owner.OnPingDocument()?.Modified();
        if (completed == DragMode.Open)
        {
            sender.Invalidate();
            if (openButton.Contains(args.CanvasLocation)) owner.OpenInteractivePreview();
        }
        return GH_ObjectResponse.Release;
    }
}
