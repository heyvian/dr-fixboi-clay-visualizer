using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
using PreviewSession = (System.Windows.Forms.Form Window, System.Action<string> Queue, System.Action ClearPending, System.Action Open, System.Action<double, double> Orbit, System.Action<System.Drawing.Size> Resize);

namespace ClayVisualizer.Grasshopper;

public sealed class ClayVisualizerInfo : GH_AssemblyInfo
{
    public override string Name => "Clay Visualizer";
    public override string Description => "Live G-code preview for Dr. FixBoi’s Clay Visualizer.";
    public override Guid Id => new("1cb1888c-d6bf-4c71-a9ce-75b6f53b1c25");
    public override string AuthorName => "Vian Esterhuizen";
    public override string AuthorContact => "https://github.com/heyvian/dr-fixboi-clay-visualizer";
}

public sealed class LiveClayPreviewComponent : GH_Component
{
    private delegate PreviewSession PreviewFactory(IWin32Window owner, Action<Bitmap> thumbnailReady, Action<string> statusChanged);
    private static readonly Lazy<PreviewFactory> CreatePreview = new(LoadPreview);
    private PreviewSession? preview;
    private Size thumbnailPixels = new(528, 324);

    internal Bitmap? Thumbnail { get; private set; }
    internal string PreviewStatus { get; private set; } = "Turn Live on to preview";
    internal bool CanOpen => preview != null;
    internal Size ThumbnailSize { get; private set; } = new(176, 108);

    public LiveClayPreviewComponent()
        : base("Live Clay Visualizer", "Clay Viz", "Drag to orbit the live clay preview. Use the corner grip to resize it.", "Clay Visualizer", "Preview")
    {
    }

    public override Guid ComponentGuid => new("88a024c6-23e5-4801-8f38-af6a317822df");
    protected override Bitmap? Icon => null;

    public override void CreateAttributes()
    {
        m_attributes = new LivePreviewAttributes(this);
    }

    protected override void RegisterInputParams(GH_InputParamManager inputs)
    {
        inputs.AddTextParameter("G-code", "G", "One G-code string or G-code lines in Grasshopper tree order.", GH_ParamAccess.tree);
        inputs[0].Optional = true;
        inputs.AddBooleanParameter("Live", "L", "Update the canvas thumbnail while enabled.", GH_ParamAccess.item, false);
    }

    protected override void RegisterOutputParams(GH_OutputParamManager outputs)
    {
    }

    protected override void SolveInstance(IGH_DataAccess access)
    {
        bool live = false;
        if (!access.GetData(1, ref live) || !live)
        {
            ClosePreview();
            PreviewStatus = "Turn Live on to preview";
            Message = "Live off";
            return;
        }

        var gcode = access.GetDataTree(0, out GH_Structure<GH_String> tree)
            ? string.Join("\n", tree.AllData(skipNulls: true).Cast<GH_String>().Select(line => line.Value))
            : string.Empty;
        if (string.IsNullOrWhiteSpace(gcode))
        {
            preview?.ClearPending();
            PreviewStatus = "Waiting for G-code…";
            ReplaceThumbnail(null);
            Message = "Waiting for G-code";
            return;
        }

        if (preview == null)
        {
            try
            {
                PreviewStatus = "Opening Clay Visualizer…";
                preview = CreatePreview.Value(global::Grasshopper.Instances.DocumentEditor, ReplaceThumbnail, UpdatePreviewStatus);
                preview.Value.Resize(thumbnailPixels);
            }
            catch (Exception error)
            {
                ClosePreview();
                PreviewStatus = "Preview unavailable";
                Message = "Preview unavailable";
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Could not open Clay Visualizer. " + error.GetBaseException().Message);
                return;
            }
        }

        preview?.Queue(gcode);
        Message = "Live";
    }

    internal void OpenInteractivePreview()
    {
        preview?.Open();
    }

    internal void ResizeThumbnail(int width, int height)
    {
        var size = new Size(Math.Clamp(width, 144, 640), Math.Clamp(height, 80, 480));
        if (ThumbnailSize == size) return;
        ThumbnailSize = size;
        Attributes.ExpireLayout();
    }

    internal void OrbitThumbnail(double turn, double tilt)
    {
        preview?.Orbit(turn, tilt);
    }

    internal void RequestThumbnailPixels(float canvasZoom)
    {
        double pixelLimit = Math.Min(1600.0 / ThumbnailSize.Width, 1200.0 / ThumbnailSize.Height);
        double scale = Math.Min(3.0 * Math.Max(1f, canvasZoom), pixelLimit);
        int width = (int)Math.Round(ThumbnailSize.Width * scale);
        int height = (int)Math.Round(ThumbnailSize.Height * scale);
        var pixels = new Size(width, height);
        if (thumbnailPixels == pixels) return;
        thumbnailPixels = pixels;
        preview?.Resize(pixels);
    }

    public override bool Write(GH_IWriter writer)
    {
        writer.SetInt32("ThumbnailWidth", ThumbnailSize.Width);
        writer.SetInt32("ThumbnailHeight", ThumbnailSize.Height);
        return base.Write(writer);
    }

    public override bool Read(GH_IReader reader)
    {
        var result = base.Read(reader);
        int width = ThumbnailSize.Width;
        int height = ThumbnailSize.Height;
        reader.TryGetInt32("ThumbnailWidth", ref width);
        reader.TryGetInt32("ThumbnailHeight", ref height);
        ResizeThumbnail(width, height);
        return result;
    }

    private void UpdatePreviewStatus(string status)
    {
        if (PreviewStatus == status) return;
        PreviewStatus = status;
        OnDisplayExpired(true);
    }

    private void ReplaceThumbnail(Bitmap? latest)
    {
        var previous = Thumbnail;
        if (previous == latest) return;
        Thumbnail = latest;
        previous?.Dispose();
        OnDisplayExpired(true);
    }

    public override void RemovedFromDocument(GH_Document document)
    {
        ClosePreview();
        base.RemovedFromDocument(document);
    }

    public override void DocumentContextChanged(GH_Document document, GH_DocumentContext context)
    {
        if (context == GH_DocumentContext.Close) ClosePreview();
        base.DocumentContextChanged(document, context);
    }

    private void ClosePreview()
    {
        var window = preview?.Window;
        preview = null;
        window?.Dispose();
        if (Thumbnail != null) ReplaceThumbnail(null);
    }

    private static PreviewFactory LoadPreview()
    {
        var pluginFolder = Path.GetDirectoryName(typeof(LiveClayPreviewComponent).Assembly.Location)!;
        var directory = Path.Combine(pluginFolder, "preview");
        var context = new PreviewLoadContext(directory);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(directory, "ClayVisualizer.Preview.dll"));
        var windowType = assembly.GetType("ClayVisualizer.Preview.PreviewWindow", throwOnError: true)!;
        return windowType.GetMethod("Create")!.CreateDelegate<PreviewFactory>();
    }
}
