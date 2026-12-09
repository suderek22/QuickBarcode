using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

internal sealed class SelectionWatcher
{
    internal sealed class Selection
    {
        internal readonly string Text;
        internal readonly Rectangle Bounds;
        internal readonly IntPtr Window;

        internal Selection(string text, Rectangle bounds, IntPtr window)
        {
            Text = text;
            Bounds = bounds;
            Window = window;
        }
    }

    private readonly Action<Selection> publish;
    private readonly Thread thread;
    private IntPtr pointerWindow;
    private AutomationElement pointedElement;
    internal volatile bool Enabled;
    internal volatile bool Stopped;

    internal SelectionWatcher(Action<Selection> publish)
    {
        this.publish = publish;
        thread = new Thread(Watch) { IsBackground = true, Name = "Text selection" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    private void Watch()
    {
        Selection previous = null;
        while (!Stopped)
        {
            if (Enabled && (GetAsyncKeyState(1) & 0x8000) == 0)
            {
                IntPtr foreground = GetForegroundWindow();
                Selection selection = Read(foreground);
                if (Enabled && foreground == GetForegroundWindow() && !Same(previous, selection))
                {
                    previous = selection;
                    publish(selection);
                }
            }
            else if (!Enabled)
            {
                previous = null;
            }
            Thread.Sleep(180);
        }
    }

    internal static bool IsSapClipboardCopy(IntPtr foreground, IntPtr owner)
    {
        if (foreground == IntPtr.Zero || owner == IntPtr.Zero) return false;
        uint foregroundProcess, ownerProcess;
        GetWindowThreadProcessId(foreground, out foregroundProcess);
        GetWindowThreadProcessId(owner, out ownerProcess);
        if (foregroundProcess == 0 || foregroundProcess != ownerProcess) return false;

        try
        {
            using (var process = System.Diagnostics.Process.GetProcessById((int)foregroundProcess))
            {
                string name = process.ProcessName;
                return name.Equals("saplogon", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("saplgpad", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("sapgui", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    private static bool Same(Selection a, Selection b)
    {
        if (a == null || b == null) return a == b;
        bool bothUsePointer = a.Bounds.Size == new Size(1, 1) && b.Bounds.Size == new Size(1, 1);
        return a.Window == b.Window && a.Text == b.Text && (bothUsePointer || a.Bounds == b.Bounds);
    }

    private Selection Read(IntPtr foreground)
    {
        if (foreground == IntPtr.Zero) return null;
        uint process;
        GetWindowThreadProcessId(foreground, out process);
        if (process == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) return null;

        try
        {
            AutomationElement focused = AutomationElement.FocusedElement;
            Selection selection = ReadAncestors(focused, foreground);
            if (selection != null) return selection;

            NativePoint cursor;
            if (GetCursorPos(out cursor) && GetAncestor(WindowFromPoint(cursor), 2) == foreground)
            {
                pointedElement = AutomationElement.FromPoint(new System.Windows.Point(cursor.X, cursor.Y));
                pointerWindow = foreground;
            }
            if (pointerWindow != foreground) return null;
            return ReadAncestors(pointedElement, foreground);
        }
        catch (ElementNotAvailableException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (COMException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private static Selection ReadAncestors(AutomationElement element, IntPtr foreground)
    {
        for (int level = 0; element != null && level < 10; level++)
        {
            object pattern;
            if (element.TryGetCurrentPattern(TextPattern.Pattern, out pattern))
            {
                var ranges = ((TextPattern)pattern).GetSelection();
                if (ranges == null || ranges.Length != 1) return null;
                string value = ranges[0].GetText(4097);
                if (String.IsNullOrEmpty(value)) return null;

                var bounds = ranges[0].GetBoundingRectangles();
                for (int i = bounds.Length - 1; i >= 0; i--)
                {
                    var rect = bounds[i];
                    if (!rect.IsEmpty && rect.Width > 0 && rect.Height > 0)
                        return new Selection(value, Rectangle.Ceiling(new RectangleF(
                            (float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height)), foreground);
                }

                // Some providers expose the selected text but omit its coordinates.
                NativePoint cursor;
                if (GetCursorPos(out cursor))
                    return new Selection(value, new Rectangle(cursor.X, cursor.Y, 1, 1), foreground);
                return null;
            }
            element = TreeWalker.ControlViewWalker.GetParent(element);
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { internal int X, Y; }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
}
