using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace ClayVisualizer.Grasshopper;

// Rhino and other add-ons can already have a different WebView2 SDK loaded.
// Keep Core and WinForms together while sharing the host's .NET UI types.
internal sealed class PreviewLoadContext(string directory) : AssemblyLoadContext("Clay Visualizer WebView2")
{
    protected override Assembly? Load(AssemblyName name)
    {
        if (name.Name is "Microsoft.Web.WebView2.Core" or "Microsoft.Web.WebView2.WinForms")
        {
            return LoadFromAssemblyPath(Path.Combine(directory, name.Name + ".dll"));
        }

        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string name)
    {
        if (string.Equals(Path.GetFileNameWithoutExtension(name), "WebView2Loader", StringComparison.OrdinalIgnoreCase))
        {
            return LoadUnmanagedDllFromPath(Path.Combine(directory, "WebView2Loader.dll"));
        }

        return IntPtr.Zero;
    }
}
