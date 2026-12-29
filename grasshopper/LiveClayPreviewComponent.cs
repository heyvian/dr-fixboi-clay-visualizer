using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
using PreviewSession = (System.Windows.Forms.Form Window, System.Action<string> Queue, System.Action ClearPending, System.Action Open);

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

    internal Bitmap? Thumbnail { get; private set; }
    internal string PreviewStatus { get; private set; } = "Turn Live on to preview";
    internal bool CanOpen => preview != null;

    public LiveClayPreviewComponent()
        : base("Live Clay Visualizer", "Clay Viz", "Preview live clay G-code on the canvas. Click the thumbnail to open the interactive preview.", "Clay Visualizer", "Preview")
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
            ? string.Join("\n", tree.AllData(skipNulls: true).Select(line => line.ToString()))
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

    internal bool OpenInteractivePreview()
    {
        if (preview is not { } session) return false;
        session.Open();
        return true;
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
