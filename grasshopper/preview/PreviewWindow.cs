using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ClayVisualizer.Preview;

internal sealed class PreviewWindow : Form
{
    private const string Protocol = "clay-visualizer/grasshopper/1";
    private const int MaxBytes = 64 * 1024 * 1024;
    private const int LegacyMaxBytes = 25 * 1024 * 1024;
    private static readonly Encoding GcodeEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly Uri Visualizer = new("https://heyvian.github.io/dr-fixboi-clay-visualizer/?grasshopper=1&bridge=3");
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    private readonly ToolStripStatusLabel status = new("Opening Clay Visualizer…");
    private readonly Timer debounce = new() { Interval = 250 };
    private readonly Timer orbitTimer = new() { Interval = 65 };
    private readonly Timer thumbnailTimer = new() { Interval = 150 };
    private readonly Timer startupTimeout = new() { Interval = 30_000 };
    private readonly Action<Bitmap> thumbnailReady;
    private readonly Action<string> statusChanged;
    private string? latest;
    private int latestBytes;
    private string? inputError;
    private string? lastSent;
    private long requestId;
    private long? awaiting;
    private bool ready;
    private bool sharedBuffer;
    private bool interactive;
    private Point? interactiveLocation;
    private Size thumbnailPixels;
    private double orbitTurn;
    private double orbitTilt;

    private PreviewWindow(Action<Bitmap> thumbnailReady, Action<string> statusChanged)
    {
        this.thumbnailReady = thumbnailReady;
        this.statusChanged = statusChanged;
        Text = "Dr. FixBoi’s Clay Visualizer · Grasshopper";
        ClientSize = new Size(1100, 760);
        MinimumSize = new Size(500, 400);
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        MoveOffscreen();
        var statusBar = new StatusStrip();
        statusBar.Items.Add(status);
        Controls.Add(browser);
        Controls.Add(statusBar);
        debounce.Tick += (_, _) =>
        {
            debounce.Stop();
            SendLatest();
        };
        orbitTimer.Tick += (_, _) => SendOrbit();
        thumbnailTimer.Tick += (_, _) => SendThumbnailRequest();
        startupTimeout.Tick += (_, _) =>
        {
            startupTimeout.Stop();
            SetStatus("Clay Visualizer did not connect. Toggle Live to retry.");
        };
        Shown += (_, _) => InitializeBrowser();
    }

    public static (Form Window, Action<string> Queue, Action ClearPending, Action Open, Action<double, double> Orbit, Action<Size> Resize) Create(
        IWin32Window owner, Action<Bitmap> thumbnailReady, Action<string> statusChanged)
    {
        var window = new PreviewWindow(thumbnailReady, statusChanged);
        try
        {
            window.Show(owner);
            return (window, window.Queue, window.ClearPending, window.Open, window.QueueOrbit, window.ResizeThumbnail);
        }
        catch
        {
            window.Dispose();
            throw;
        }
    }

    protected override bool ShowWithoutActivation => !interactive;

    private void MoveOffscreen()
    {
        // Keep the control sized and initialized while only its canvas thumbnail is in use.
        Opacity = 0;
        var desktop = SystemInformation.VirtualScreen;
        Location = new Point(desktop.Right + 32, desktop.Top);
    }

    private void Open()
    {
        if (!interactive)
        {
            interactive = true;
            var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = interactiveLocation ?? new Point(screen.Left + Math.Max(0, (screen.Width - Width) / 2),
                screen.Top + Math.Max(0, (screen.Height - Height) / 2));
            Opacity = 1;
        }
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs args)
    {
        base.OnFormClosing(args);
        if (args.Cancel || args.CloseReason != CloseReason.UserClosing || !interactive) return;

        args.Cancel = true;
        interactive = false;
        interactiveLocation = RestoreBounds.Location;
        WindowState = FormWindowState.Normal;
        MoveOffscreen();
        SendThumbnailRequest();
    }

    private void ResizeThumbnail(Size pixels)
    {
        if (thumbnailPixels == pixels) return;
        thumbnailPixels = pixels;
        if (!ready || latest == null) return;

        thumbnailTimer.Stop();
        thumbnailTimer.Start();
    }

    private void SendThumbnailRequest()
    {
        thumbnailTimer.Stop();
        try
        {
            var core = browser.CoreWebView2;
            if (ready && latest != null && core != null && IsVisualizerPage(core.Source))
            {
                core.PostWebMessageAsJson(JsonSerializer.Serialize(new
                {
                    protocol = Protocol, type = "thumbnail", width = thumbnailPixels.Width, height = thumbnailPixels.Height
                }));
            }
        }
        catch (InvalidOperationException)
        {
            SetStatus("The preview disconnected. Toggle Live to retry.");
        }
    }

    private void SetStatus(string message)
    {
        status.Text = message;
        statusChanged(message);
    }

    private void QueueOrbit(double turn, double tilt)
    {
        if (!ready) return;
        orbitTurn += turn;
        orbitTilt += tilt;
        if (!orbitTimer.Enabled) orbitTimer.Start();
    }

    private void SendOrbit()
    {
        orbitTimer.Stop();
        double turn = orbitTurn;
        double tilt = orbitTilt;
        orbitTurn = orbitTilt = 0;
        var core = browser.CoreWebView2;
        if (!ready || core == null || !IsVisualizerPage(core.Source)) return;
        try
        {
            core.PostWebMessageAsJson(JsonSerializer.Serialize(new { protocol = Protocol, type = "orbit", turn, tilt }));
        }
        catch (InvalidOperationException)
        {
            SetStatus("The preview disconnected. Toggle Live to retry.");
        }
    }

    private void Queue(string gcode)
    {
        if (gcode == latest) return;
        int bytes = gcode.Length > MaxBytes ? gcode.Length : GcodeEncoding.GetByteCount(gcode);
        if (bytes > MaxBytes)
        {
            ClearPending();
            inputError = $"G-code is {bytes / 1048576.0:0.#} MB. The preview limit is 64 MB.";
            SetStatus(inputError);
            return;
        }

        inputError = null;
        latest = gcode;
        latestBytes = bytes;
        debounce.Stop();
        debounce.Start();
    }

    private void ClearPending()
    {
        inputError = null;
        latest = null;
        lastSent = null;
        debounce.Stop();
        thumbnailTimer.Stop();
        SetStatus("Waiting for G-code…");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            debounce.Dispose();
            orbitTimer.Dispose();
            thumbnailTimer.Dispose();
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
                SetStatus(inputError ?? "Connecting to Clay Visualizer…");
                startupTimeout.Stop();
                startupTimeout.Start();
            };
            core.NavigationCompleted += (_, args) =>
            {
                if (args.IsSuccess) return;
                startupTimeout.Stop();
                SetStatus("Could not load Clay Visualizer. Check your connection and toggle Live to retry.");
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
                        SetStatus("Could not open the link in your browser.");
                    }
                }
            };
            core.WebMessageReceived += ReceiveMessage;
            core.Navigate(Visualizer.AbsoluteUri);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            if (!IsDisposed) SetStatus("Install the Microsoft Edge WebView2 Runtime, then retry.");
        }
        catch (Exception error)
        {
            if (!IsDisposed) SetStatus("Could not open Clay Visualizer. " + error.Message);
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

        if (!sharedBuffer && latestBytes > LegacyMaxBytes)
        {
            SetStatus("Reload the preview to connect to the latest Clay Visualizer for large files.");
            return;
        }

        long id = ++requestId;
        try
        {
            if (sharedBuffer && latestBytes >= 1024 * 1024)
            {
                using var buffer = core.Environment.CreateSharedBuffer((ulong)latestBytes);
                using (var writer = new StreamWriter(buffer.OpenStream(), GcodeEncoding)) writer.Write(latest);
                string message = JsonSerializer.Serialize(new
                {
                    protocol = Protocol, type = "gcode", id, thumbnail = true, width = thumbnailPixels.Width, height = thumbnailPixels.Height
                });
                core.PostSharedBufferToScript(buffer, CoreWebView2SharedBufferAccess.ReadOnly, message);
            }
            else
            {
                string message = JsonSerializer.Serialize(new
                {
                    protocol = Protocol, type = "gcode", id, gcode = latest, thumbnail = true, width = thumbnailPixels.Width, height = thumbnailPixels.Height
                });
                core.PostWebMessageAsJson(message);
            }
            lastSent = latest;
            awaiting = id;
            SetStatus("Updating preview…");
        }
        catch (Exception error) when (error is InvalidOperationException or COMException or NotImplementedException or IOException)
        {
            SetStatus("Could not send G-code to the preview. Toggle Live to retry.");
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
                    sharedBuffer = message.TryGetProperty("sharedBuffer", out var support) && support.ValueKind == JsonValueKind.True;
                    SetStatus(inputError ?? (latest == null ? "Waiting for G-code…" : "G-code queued…"));
                    SendLatest();
                    break;
                case "unavailable":
                    startupTimeout.Stop();
                    SetStatus(ReadString(message, "message") ?? "Clay Visualizer is unavailable.");
                    break;
                case "result":
                    if (!message.TryGetProperty("id", out var value) || value.ValueKind != JsonValueKind.Number
                        || !value.TryGetInt64(out var id) || id != awaiting) return;
                    awaiting = null;
                    if (latest != null)
                    {
                        SetStatus(ReadString(message, "state") == "rendered"
                            ? "Live preview updated."
                            : ReadString(message, "message") ?? "Waiting for the latest G-code…");
                    }
                    SendLatest();
                    break;
                case "thumbnail":
                    if (latest != null) ReadThumbnail(ReadString(message, "thumbnail"));
                    break;
            }
        }
        catch (JsonException)
        {
            // The visualizer also runs in hosts that can emit unrelated messages.
        }
    }

    private void ReadThumbnail(string? thumbnail)
    {
        if (string.IsNullOrEmpty(thumbnail) || thumbnail.Length > 2 * 1024 * 1024) return;
        try
        {
            using var buffer = new MemoryStream(Convert.FromBase64String(thumbnail));
            using var image = Image.FromStream(buffer, useEmbeddedColorManagement: false, validateImageData: true);
            if (image.Width <= 1600 && image.Height <= 1200) thumbnailReady(new Bitmap(image));
        }
        catch (Exception error) when (error is FormatException or ArgumentException)
        {
            // Keep the last valid thumbnail if the message could not be decoded.
        }
    }

    private static string? ReadString(JsonElement message, string property)
    {
        return message.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}
