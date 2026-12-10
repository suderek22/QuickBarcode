using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        bool firstInstance;
        using (var mutex = new Mutex(true, "Local\\QuickBarcode.Tray", out firstInstance))
        {
            if (!firstInstance) return;
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs args)
            {
                var error = args.ExceptionObject as Exception;
                if (error != null) Diagnostics.Error("Unhandled exception", error);
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs args)
            {
                Diagnostics.Error("Unhandled UI exception in " + Diagnostics.UiPhase, args.Exception);
                MessageBox.Show("QuickBarcode encountered an error. See QuickBarcode.log in %LOCALAPPDATA%\\QuickBarcode.",
                    "QuickBarcode", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.AssemblyResolve += LoadEmbeddedAssembly;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var diagnostics = new Diagnostics())
            using (var app = new TrayApp())
            {
                Diagnostics.UiPhase = "idle";
                Application.Run(app);
            }
        }
    }

    private static Assembly LoadEmbeddedAssembly(object sender, ResolveEventArgs args)
    {
        if (new AssemblyName(args.Name).Name != "QRCoder") return null;
        using (var stream = typeof(Program).Assembly.GetManifestResourceStream("QRCoder.dll"))
        using (var buffer = new MemoryStream())
        {
            if (stream == null) throw new FileNotFoundException("Embedded QRCoder.dll is missing.");
            stream.CopyTo(buffer);
            return Assembly.Load(buffer.ToArray());
        }
    }
}

internal sealed class TrayApp : ApplicationContext
{
    private readonly string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "QuickBarcode.ini");
    private readonly BarcodePopup popup = new BarcodePopup();
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu;
    private readonly SelectionWatcher selection;
    private readonly ClipboardListener listener;
    private readonly ToolStripMenuItem updateItem;
    private IntPtr sapCopyWindow;
    private readonly Timer clipboardRetry = new Timer { Interval = 70 };
    private Settings settings;
    private int clipboardAttempts;
    private uint clipboardSequence;
    private volatile bool exiting;
    private Form dialog;

    internal TrayApp()
    {
        string legacySettings = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MouseBarcode.ini");
        settings = Settings.Load(File.Exists(settingsPath) ? settingsPath : legacySettings);
        menu = new ContextMenuStrip();
        menu.Items.Add("Manual input", null, delegate { OpenManualInput(); });
        menu.Items.Add("Settings", null, delegate { OpenSettings(); });
        updateItem = new ToolStripMenuItem("Check for updates");
        updateItem.Click += delegate { CheckForUpdates(); };
        menu.Items.Add(updateItem);
        menu.Items.Add("Quit", null, delegate { ExitThread(); });
        tray = new NotifyIcon
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            Text = "QuickBarcode",
            ContextMenuStrip = menu,
            Visible = true
        };

        // Create the handle on the UI thread before starting selection polling.
        var popupHandle = popup.Handle;
        selection = new SelectionWatcher(PublishSelection);
        listener = new ClipboardListener(ClipboardChanged);
        clipboardRetry.Tick += delegate { ReadClipboard(); };
        ApplyMode();
    }

    private void ApplyMode()
    {
        clipboardRetry.Stop();
        clipboardSequence = GetClipboardSequenceNumber();
        selection.Enabled = !settings.ClipboardMode;
        popup.Dismiss();
    }

    private void PublishSelection(SelectionWatcher.Selection current)
    {
        if (exiting) return;
        try
        {
            popup.BeginInvoke((MethodInvoker)delegate
            {
                if (exiting || settings.ClipboardMode || dialog != null) return;
                if (current == null)
                {
                    if (!popup.IsManual) popup.Dismiss();
                }
                else if (current.Window == SelectionWatcher.GetForegroundWindow())
                    popup.Present(current.Text, settings.Format, settings.PopupSize, current.Bounds, false);
            });
        }
        catch (InvalidOperationException) { }
    }

    private void CheckForUpdates()
    {
        updateItem.Enabled = false;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string result;
            bool offerReleases;
            ReleaseCheck.Check(out result, out offerReleases);
            if (exiting) return;
            try
            {
                popup.BeginInvoke((MethodInvoker)delegate
                {
                    if (exiting) return;
                    updateItem.Enabled = true;
                    if (!offerReleases)
                    {
                        MessageBox.Show(result, "QuickBarcode");
                        return;
                    }

                    if (MessageBox.Show(result + "\r\n\r\nOpen GitHub Releases?", "QuickBarcode",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        System.Diagnostics.Process.Start(ReleaseCheck.ReleasesUrl);
                });
            }
            catch (InvalidOperationException) { }
        });
    }

    private void ClipboardChanged()
    {
        uint sequence = GetClipboardSequenceNumber();
        if (sequence == clipboardSequence) return;
        clipboardSequence = sequence;
        sapCopyWindow = IntPtr.Zero;
        if (!settings.ClipboardMode)
        {
            IntPtr foreground = SelectionWatcher.GetForegroundWindow();
            if (dialog != null || !SelectionWatcher.IsSapClipboardCopy(foreground, GetClipboardOwner())) return;
            sapCopyWindow = foreground;
        }
        clipboardAttempts = 5;
        ReadClipboard();
    }

    private void ReadClipboard()
    {
        clipboardRetry.Stop();
        if (dialog is ManualInputDialog || clipboardSequence != GetClipboardSequenceNumber()) return;
        if (!settings.ClipboardMode &&
            (sapCopyWindow == IntPtr.Zero || sapCopyWindow != SelectionWatcher.GetForegroundWindow() || dialog != null))
            return;
        try
        {
            string value = Clipboard.GetText(TextDataFormat.UnicodeText);
            if (value.Length == 0) popup.Dismiss();
            else if (settings.ClipboardMode) popup.Present(value, settings.Format, settings.PopupSize, Rectangle.Empty, true);
            else
            {
                Point pointer = Cursor.Position;
                popup.Present(value, settings.Format, settings.PopupSize, new Rectangle(pointer, new Size(1, 1)), false, sapCopyWindow);
            }
        }
        catch (ExternalException)
        {
            if (--clipboardAttempts > 0) clipboardRetry.Start();
        }
    }

    private void OpenManualInput()
    {
        if (dialog != null)
        {
            dialog.Activate();
            return;
        }

        popup.Dismiss();
        var input = new ManualInputDialog();
        dialog = input;
        input.FormClosed += delegate
        {
            dialog = null;
            if (!exiting && input.DialogResult == DialogResult.OK)
                popup.Present(input.Value, settings.Format, settings.PopupSize, Rectangle.Empty, true, manual: true);
        };
        input.Show();
    }

    private void OpenSettings()
    {
        if (dialog != null)
        {
            dialog.Activate();
            return;
        }

        popup.Dismiss();
        dialog = new SettingsDialog(settings, SaveSettings);
        dialog.FormClosed += delegate { dialog = null; };
        dialog.Show();
    }

    private void SaveSettings(Settings updated)
    {
        updated.Save(settingsPath);
        settings = updated;
        ApplyMode();
    }

    protected override void ExitThreadCore()
    {
        exiting = true;
        selection.Stopped = true;
        listener.Dispose();
        clipboardRetry.Dispose();
        tray.Visible = false;
        Icon icon = tray.Icon;
        tray.Dispose();
        icon.Dispose();
        if (dialog != null) dialog.Close();
        menu.Dispose();
        popup.Dispose();
        base.ExitThreadCore();
    }

    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
}

internal sealed class ClipboardListener : NativeWindow, IDisposable
{
    private readonly Action changed;

    internal ClipboardListener(Action changed)
    {
        this.changed = changed;
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        if (!AddClipboardFormatListener(Handle))
        {
            int error = Marshal.GetLastWin32Error();
            DestroyHandle();
            throw new System.ComponentModel.Win32Exception(error);
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x031D) changed(); // WM_CLIPBOARDUPDATE
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        RemoveClipboardFormatListener(Handle);
        DestroyHandle();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")]
    private static extern bool RemoveClipboardFormatListener(IntPtr window);
}
