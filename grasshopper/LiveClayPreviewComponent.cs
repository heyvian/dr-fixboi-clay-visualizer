using System;
using System.Drawing;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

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
    private PreviewWindow? window;
    private bool closedByUser;

    public LiveClayPreviewComponent()
        : base("Live Clay Visualizer", "Clay Viz", "Preview live clay G-code in a separate window.", "Clay Visualizer", "Preview")
    {
    }

    public override Guid ComponentGuid => new("88a024c6-23e5-4801-8f38-af6a317822df");
    protected override Bitmap? Icon => null;

    protected override void RegisterInputParams(GH_InputParamManager inputs)
    {
        inputs.AddTextParameter("G-code", "G", "One G-code string or G-code lines in Grasshopper tree order.", GH_ParamAccess.tree);
        inputs[0].Optional = true;
        inputs.AddBooleanParameter("Live", "L", "Open the preview and send updates while enabled.", GH_ParamAccess.item, false);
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
            closedByUser = false;
            Message = "Live off";
            return;
        }

        if (closedByUser)
        {
            Message = "Toggle Live to reopen";
            return;
        }

        var gcode = access.GetDataTree(0, out GH_Structure<GH_String> tree)
            ? string.Join("\n", tree.AllData(skipNulls: true).Select(line => line.ToString()))
            : string.Empty;
        if (string.IsNullOrWhiteSpace(gcode))
        {
            window?.ClearPending();
            Message = "Waiting for G-code";
            return;
        }

        if (window == null)
        {
            var preview = new PreviewWindow();
            window = preview;
            preview.FormClosed += (_, _) =>
            {
                if (window != preview) return;
                window = null;
                closedByUser = true;
                Message = "Toggle Live to reopen";
                OnDisplayExpired(false);
            };
            preview.Show(global::Grasshopper.Instances.DocumentEditor);
        }

        window?.Queue(gcode);
        Message = "Live";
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
        var preview = window;
        window = null;
        preview?.Close();
    }
}
