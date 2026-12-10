using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class BarcodePopup : Form
{
    private readonly Timer timer = new Timer { Interval = 30 };
    private readonly Stopwatch lifetime = new Stopwatch();
    private readonly Timer qrPoll = new Timer { Interval = 40 };
    private readonly Stopwatch qrElapsed = new Stopwatch();
    private Task<List<BitArray>> qrWork;
    private Action<List<BitArray>, string> activeQr;
    private Action<bool> nextQr;
    private List<int> symbols;
    private List<BitArray> qrModules;

    internal bool IsManual { get; private set; }
    private string caption;
    private string error;
    private IntPtr sourceWindow;

    internal BarcodePopup()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.White;
        DoubleBuffered = true;
        qrPoll.Tick += delegate { PollQr(); };
        timer.Tick += delegate
        {
            double elapsed = lifetime.Elapsed.TotalMilliseconds;
            if (elapsed >= 15000 ||
                (sourceWindow != IntPtr.Zero && sourceWindow != SelectionWatcher.GetForegroundWindow()))
                Dismiss();
            else if (elapsed > 14500) Opacity = (15000 - elapsed) / 500;
        };
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000 | 0x00000080; // NOACTIVATE and TOOLWINDOW
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0021) // WM_MOUSEACTIVATE
        {
            message.Result = new IntPtr(3); // MA_NOACTIVATE
            return;
        }
        base.WndProc(ref message);
    }

    internal void Present(string value, BarcodeFormat format, Size size, Rectangle anchor, bool clipboard,
        IntPtr sourceWindow = default(IntPtr), bool manual = false)
    {
        nextQr = null;
        activeQr = null;
        IsManual = manual;
        if (format == BarcodeFormat.QrCode && value.Length <= 4096)
        {
            Dismiss();
            IsManual = manual;
            IntPtr foreground = clipboard ? IntPtr.Zero : SelectionWatcher.GetForegroundWindow();
            nextQr = delegate(bool encoderAvailable)
            {
                Action<List<BitArray>, string> completed = delegate(List<BitArray> matrix, string failure)
                {
                    if (foreground != IntPtr.Zero && foreground != SelectionWatcher.GetForegroundWindow())
                    {
                        Dismiss();
                        return;
                    }
                    ShowResult(value, size, anchor, clipboard, sourceWindow, manual, matrix, failure);
                };
                if (encoderAvailable) StartQr(value, completed);
                else completed(null, "QR generation timed out. See QuickBarcode.log.");
            };
            if (qrWork == null || !qrElapsed.IsRunning) CompleteQueue(qrWork == null);
            return;
        }

        ShowResult(value, size, anchor, clipboard, sourceWindow, manual, null, null);
    }

    private void CompleteQueue(bool encoderAvailable)
    {
        Action<bool> start = nextQr;
        nextQr = null;
        if (start != null) start(encoderAvailable);
    }

    private void StartQr(string value, Action<List<BitArray>, string> completed)
    {
        activeQr = completed;
        qrElapsed.Restart();
        Diagnostics.QrPhase = "encoding " + value.Length + " UTF-16 code units";
        qrWork = Task.Factory.StartNew(delegate { return QrCode.Encode(value); },
            System.Threading.CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
        qrPoll.Start();
    }

    private void PollQr()
    {
        if (!qrWork.IsCompleted)
        {
            if (qrElapsed.ElapsedMilliseconds < 10000) return;
            if (qrElapsed.IsRunning)
            {
                qrElapsed.Stop();
                Diagnostics.Write("QR encoder timed out; QR phase: " + Diagnostics.QrPhase + ".");
                Diagnostics.QrPhase = "timed out";
            }
            var timedOut = activeQr;
            activeQr = null;
            if (timedOut != null)
                timedOut(null, "QR generation timed out. See QuickBarcode.log.");
            CompleteQueue(false);
            return;
        }

        var completed = activeQr;
        List<BitArray> matrix = null;
        string failure = null;
        if (qrWork.IsFaulted)
        {
            Exception cause = qrWork.Exception.GetBaseException();
            var invalid = cause as QrInputTooLongException;
            if (invalid != null)
                failure = invalid.Message;
            else
            {
                Diagnostics.Error("QR encoding failed", cause);
                failure = "QR generation failed. See QuickBarcode.log.";
            }
        }
        else matrix = qrWork.Result;

        qrPoll.Stop();
        qrWork = null;
        activeQr = null;
        Diagnostics.QrPhase = "idle";
        if (completed != null) completed(matrix, failure);
        CompleteQueue(true);
    }

    private void ShowResult(string value, Size size, Rectangle anchor, bool clipboard, IntPtr sourceWindow,
        bool manual, List<BitArray> matrix, string failure)
    {
        Diagnostics.UiPhase = "showing barcode";
        try { ShowBarcode(value, size, anchor, clipboard, sourceWindow, manual, matrix, failure); }
        finally { Diagnostics.UiPhase = "idle"; }
    }

    private void ShowBarcode(string value, Size size, Rectangle anchor, bool clipboard, IntPtr sourceWindow,
        bool manual, List<BitArray> matrix, string failure)
    {
        error = failure;
        symbols = null;
        qrModules = matrix;
        IsManual = manual;
        caption = (value.Length > 120 ? value.Substring(0, 120) + "\u2026" : value).Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");

        try
        {
            if (value.Length > 4096) throw new ArgumentException("This text is too long for the barcode window.");
            if (matrix == null && failure == null) symbols = Code128.Encode(value);
        }
        catch (ArgumentException ex)
        {
            error = ex.Message;
        }

        // Clipboard notifications use the monitor under the pointer.
        Rectangle work = (clipboard ? Screen.FromPoint(Cursor.Position) : Screen.FromRectangle(anchor)).WorkingArea;
        int width = Math.Min(size.Width, work.Width);
        int height = Math.Min(size.Height, work.Height);
        int x = clipboard ? work.Right - width - 12 : anchor.Right + 8;
        int y = clipboard ? work.Top + 12 : anchor.Top;
        if (!clipboard && x + width > work.Right)
            x = anchor.Left - width - 8;
        if (!clipboard && x < work.Left)
        {
            x = anchor.Left;
            y = anchor.Bottom + 8;
            if (y + height > work.Bottom) y = anchor.Top - height - 8;
        }
        x = Math.Max(work.Left, Math.Min(x, work.Right - width));
        y = Math.Max(work.Top, Math.Min(y, work.Bottom - height));

        Bounds = new Rectangle(x, y, width, height);
        Opacity = 1;
        if (!Visible) Show();
        Invalidate();
        timer.Stop();
        this.sourceWindow = sourceWindow;
        if ((clipboard && !manual) || sourceWindow != IntPtr.Zero)
        {
            lifetime.Restart();
            timer.Start();
        }
    }

    internal void Dismiss()
    {
        nextQr = null;
        activeQr = null;
        timer.Stop();
        lifetime.Reset();
        Hide();
        Opacity = 1;
        symbols = null;
        qrModules = null;
        IsManual = false;
        caption = null;
        error = null;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Dismiss();
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        string previousPhase = Diagnostics.UiPhase;
        Diagnostics.UiPhase = qrModules == null ? "painting barcode popup" : "painting QR popup";
        try { PaintBarcode(e); }
        finally { Diagnostics.UiPhase = previousPhase; }
    }

    private void PaintBarcode(PaintEventArgs e)
    {
        base.OnPaint(e);
        int width = ClientSize.Width;
        int height = ClientSize.Height;
        e.Graphics.DrawRectangle(Pens.LightGray, 0, 0, width - 1, height - 1);
        var centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

        if (qrModules != null && DrawQrCode(e.Graphics, width, height))
        {
            TextRenderer.DrawText(e.Graphics, caption, Font,
                new Rectangle(8, height - 25, width - 16, 20), Color.Black, centered);
            return;
        }

        if (symbols != null)
        {
            // Reserve ten quiet-zone modules on both ends and use whole pixel widths.
            int modules = ((symbols.Count - 1) * 11) + 13 + 20;
            int scale = (width - 16) / modules;
            if (scale > 0)
            {
                int x = (width - modules * scale) / 2 + 10 * scale;
                foreach (int symbol in symbols)
                {
                    bool bar = true;
                    foreach (char digit in Code128.Patterns[symbol])
                    {
                        int run = (digit - '0') * scale;
                        if (bar) e.Graphics.FillRectangle(Brushes.Black, x, 12, run, height - 40);
                        x += run;
                        bar = !bar;
                    }
                }
                TextRenderer.DrawText(e.Graphics, caption, Font,
                    new Rectangle(8, height - 25, width - 16, 20), Color.Black, centered);
                return;
            }
        }

        TextRenderer.DrawText(e.Graphics, error ?? (qrModules != null ? "Increase the window size or use shorter text."
                : "Widen the window or use shorter text."), Font,
            new Rectangle(10, 8, width - 20, height - 16), Color.Black,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private bool DrawQrCode(Graphics graphics, int width, int height)
    {
        // The matrix includes the four-module quiet zone on every side.
        int modules = qrModules.Count;
        int scale = Math.Min(width - 16, height - 30) / modules;
        if (scale <= 0) return false;

        int left = (width - modules * scale) / 2;
        int top = (height - 24 - modules * scale) / 2;
        var darkModules = new List<Rectangle>();
        for (int row = 0; row < modules; row++)
        {
            for (int column = 0; column < modules; column++)
            {
                if (qrModules[row][column])
                    darkModules.Add(new Rectangle(left + column * scale, top + row * scale, scale, scale));
            }
        }
        graphics.FillRectangles(Brushes.Black, darkModules.ToArray());
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            qrPoll.Dispose();
        }
        base.Dispose(disposing);
    }
}
