using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Private one-shot timer. No global timer-resolution request, affinity change or spin loop.
sealed class Pacer : IDisposable
{
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

    readonly SafeWaitHandle timer;
    internal Pacer()
    {
        if (!OperatingSystem.IsWindows()) return;
        timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x00100002);
        Need(!timer.IsInvalid, "could not create private high-resolution waitable timer");
    }
    internal void Wait(long zero, int pump)
    {
        double left = pump * 1000d / 60 - Ms(zero);
        if (left <= 0) return;
        if (timer == null) { Thread.Sleep(TimeSpan.FromMilliseconds(left)); return; }
        long due = -Math.Max(1, (long)(left * 10000));
        Need(SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false) && WaitForSingleObject(timer, 2000) == 0,
             "private pacing timer failed");
    }
    internal object Baseline(Process self)
    {
        var ticks = new List<double>();
        double previous = 0;
        var cpu = self.TotalProcessorTime;
        long zero = Stopwatch.GetTimestamp();
        for (int pump = 1; pump <= 120; pump++)
        {
            Wait(zero, pump);
            if (pump % 2 != 0) continue;
            var now = Ms(zero);
            if (previous != 0) ticks.Add(now - previous);
            previous = now;
        }
        return new { wallMs = Round(Ms(zero)), cpuMs = Round((self.TotalProcessorTime - cpu).TotalMilliseconds),
            tickSpacingMs = Bounds(ticks) };
    }
    public void Dispose() => timer?.Dispose();
}
