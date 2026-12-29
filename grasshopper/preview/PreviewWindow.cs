using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ClayVisualizer.Preview;

internal sealed class PreviewWindow : Form
{
    private const string Protocol = "clay-visualizer/grasshopper/1";
    private const int MaxBytes = 25 * 1024 * 1024;
    private static readonly Uri Visualizer = new("https://heyvian.github.io/dr-fixboi-clay-visualizer/?grasshopper=1");
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel status = new("Opening Clay Visualizer…");
    private readonly Timer debounce = new() { Interval = 250 };
    private readonly Timer startupTimeout = new() { Interval = 30_000 };
    private string? latest;
    private string? lastSent;
    private long requestId;
    private long? awaiting;
    private bool ready;

    private PreviewWindow()
    {
        Text = "Dr. FixBoi’s Clay Visualizer · Grasshopper";
        ClientSize = new Size(1100, 760);
        MinimumSize = new Size(500, 400);
        ShowInTaskbar = false;
        var statusBar = new StatusStrip();
        statusBar.Items.Add(status);
        Controls.Add(browser);
        Controls.Add(statusBar);
        debounce.Tick += (_, _) =>
        {
            debounce.Stop();
            SendLatest();
        };
        startupTimeout.Tick += (_, _) =>
        {
            startupTimeout.Stop();
            status.Text = "Clay Visualizer did not connect. Close the preview and toggle Live to retry.";
        };
        Shown += (_, _) => InitializeBrowser();
    }

    public static (Form Window, Action<string> Queue, Action ClearPending) Create()
    {
        var window = new PreviewWindow();
        return (window, window.Queue, window.ClearPending);
    }

    private void Queue(string gcode)
    {
        if (gcode == latest) return;
        if (gcode.Length > MaxBytes || Encoding.UTF8.GetByteCount(gcode) > MaxBytes)
        {
            ClearPending();
            status.Text = "Send up to 25 MB of G-code.";
            return;
        }

        latest = gcode;
        debounce.Stop();
        debounce.Start();
    }

    private void ClearPending()
    {
        latest = null;
        lastSent = null;
        debounce.Stop();
        status.Text = "Waiting for G-code…";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            debounce.Dispose();
            startupTimeout.Dispose();
        }
        base.Dispose(disposing);
    }

    private async void InitializeBrowser()
    {
        try
        {
            var userData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DrFixBoi", "ClayVisualizer", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
            if (IsDisposed) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (IsDisposed) return;

            var core = browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.NavigationStarting += (_, args) =>
            {
                args.Cancel = !IsVisualizerPage(args.Uri);
                if (args.Cancel) return;
                ready = false;
                awaiting = null;
                lastSent = null;
                status.Text = "Connecting to Clay Visualizer…";
                startupTimeout.Stop();
                startupTimeout.Start();
            };
            core.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess) return;
                startupTimeout.Stop();
                status.Text = "Could not load Clay Visualizer. Check your internet connection and reopen the preview.";
            };
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (args.IsUserInitiated && Uri.TryCreate(args.Uri, UriKind.Absolute, out var link) && link.Scheme == Uri.UriSchemeHttps)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        status.Text = "Could not open the link in your browser.";
                    }
                }
            };
            core.WebMessageReceived += ReceiveMessage;
            core.Navigate(Visualizer.AbsoluteUri);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            if (!IsDisposed) status.Text = "Install the Microsoft Edge WebView2 Runtime, then retry.";
        }
        catch (Exception error)
        {
            if (!IsDisposed) status.Text = "Could not open Clay Visualizer. " + error.Message;
        }
    }

    private static bool IsVisualizerPage(string source)
    {
        return Uri.TryCreate(source, UriKind.Absolute, out var uri)
            && uri.Scheme == Visualizer.Scheme && uri.IdnHost == Visualizer.IdnHost
            && uri.Port == Visualizer.Port && uri.AbsolutePath == Visualizer.AbsolutePath
            && uri.Query == Visualizer.Query;
    }

    private void SendLatest()
    {
        if (!ready || debounce.Enabled || awaiting != null || latest == null || latest == lastSent) return;
        var core = browser.CoreWebView2;
        if (core == null || !IsVisualizerPage(core.Source)) return;

        long id = ++requestId;
        string message = JsonSerializer.Serialize(new { protocol = Protocol, type = "gcode", id, gcode = latest });
        try
        {
            core.PostWebMessageAsJson(message);
            lastSent = latest;
            awaiting = id;
            status.Text = "Updating preview…";
        }
        catch (InvalidOperationException)
        {
            status.Text = "The preview disconnected. Reopen the window to retry.";
        }
    }

    private void ReceiveMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!IsVisualizerPage(args.Source)) return;
        try
        {
            using var json = JsonDocument.Parse(args.WebMessageAsJson);
            var message = json.RootElement;
            if (message.ValueKind != JsonValueKind.Object || ReadString(message, "protocol") != Protocol) return;

            switch (ReadString(message, "type"))
            {
                case "ready":
                    startupTimeout.Stop();
                    ready = true;
                    status.Text = "Waiting for G-code…";
                    SendLatest();
                    break;
                case "unavailable":
                    startupTimeout.Stop();
                    status.Text = ReadString(message, "message") ?? "Clay Visualizer is unavailable.";
                    break;
                case "result":
                    if (!message.TryGetProperty("id", out var value) || value.ValueKind != JsonValueKind.Number
                        || !value.TryGetInt64(out var id) || id != awaiting) return;
                    awaiting = null;
                    if (latest != null)
                    {
                        status.Text = ReadString(message, "state") == "rendered"
                            ? "Live preview updated."
                            : ReadString(message, "message") ?? "Waiting for the latest G-code…";
                    }
                    SendLatest();
                    break;
            }
        }
        catch (JsonException)
        {
            // The visualizer also runs in hosts that can emit unrelated messages.
        }
    }

    private static string? ReadString(JsonElement message, string property)
    {
        return message.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
