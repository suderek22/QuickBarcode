using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

internal sealed class Diagnostics : IDisposable
{
    private static readonly object logLock = new object();
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    private static readonly string logPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QuickBarcode", "QuickBarcode.log");
    private readonly ManualResetEvent stopping = new ManualResetEvent(false);
    private readonly System.Windows.Forms.Timer heartbeat = new System.Windows.Forms.Timer { Interval = 500 };
    private readonly Thread watchdog;
    private long lastHeartbeat;
    internal static volatile string UiPhase = "startup";
    internal static volatile string QrPhase = "idle";

    internal Diagnostics()
    {
        Write("Started " + Assembly.GetExecutingAssembly().GetName().Version + "; OS " +
            Environment.OSVersion.Version + "; CLR " + Environment.Version + "; " +
            (Environment.Is64BitProcess ? "64-bit" : "32-bit") + " process.");
        lastHeartbeat = clock.ElapsedMilliseconds;
        heartbeat.Tick += delegate { Interlocked.Exchange(ref lastHeartbeat, clock.ElapsedMilliseconds); };
        heartbeat.Start();
        watchdog = new Thread(Watch) { IsBackground = true, Name = "QuickBarcode watchdog" };
        watchdog.Start();
    }

    private void Watch()
    {
        bool reported = false;
        while (!stopping.WaitOne(1000))
        {
            long elapsed = clock.ElapsedMilliseconds - Interlocked.Read(ref lastHeartbeat);
            if (elapsed >= 10000 && !reported)
            {
                Write("UI heartbeat stalled for " + elapsed + " ms; UI phase: " + UiPhase +
                    "; QR phase: " + QrPhase + ".");
                reported = true;
            }
            else if (elapsed < 10000 && reported)
            {
                Write("UI heartbeat resumed.");
                reported = false;
            }
        }
    }

    internal static void Error(string context, Exception error)
    {
        // Exception messages can contain user input. Record the type and stack only.
        for (Exception current = error; current != null; current = current.InnerException)
            context += Environment.NewLine + current.GetType().FullName + Environment.NewLine + current.StackTrace;
        Write(context);
    }

    internal static void Write(string message)
    {
        lock (logLock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                if (File.Exists(logPath) && new FileInfo(logPath).Length >= 1024 * 1024)
                {
                    File.Delete(logPath + ".old");
                    File.Move(logPath, logPath + ".old");
                }
                File.AppendAllText(logPath, DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public void Dispose()
    {
        heartbeat.Dispose();
        stopping.Set();
        watchdog.Join();
        stopping.Dispose();
    }
}
