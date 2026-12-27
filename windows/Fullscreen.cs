using System;
using System.Text;
using System.Threading;

/// Notices games, films and slide shows that fill the whole screen. Windows itself only reports some games, not the ones in a borderless window.
/// The idea is from Andrey Kiryantsev's pull request.
static class Fullscreen
{
    /// `all` = false asks only about the games Windows reports.
    public static bool Now(bool all)
    {
        if (Native.SHQueryUserNotificationState(out int q) == 0 && q == 3) return true;
        if (!all) return false;
        var h = Native.GetForegroundWindow(); if (h == IntPtr.Zero || !Native.IsWindowVisible(h)) return false;
        Native.GetWindowThreadProcessId(h, out uint pid); if (pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id) return false;
        var name = new StringBuilder(64); Native.GetClassName(h, name, name.Capacity); if (Desktop(name.ToString())) return false;
        var i = new Native.MONITORINFO { size = 40 };
        return Native.GetWindowRect(h, out var r) && Native.GetMonitorInfo(Native.MonitorFromPoint(new Native.POINT { x = (r.l + r.r) / 2, y = (r.t + r.b) / 2 }, 2), ref i) && Fills(r, i.all, (Native.GetWindowLong(h, -16) & 0xC00000) == 0xC00000);
    }
    /// The desktop and the taskbar are as big as the screen too.
    public static bool Desktop(string name) => name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd";
    /// An ordinary maximized window still has its title bar.
    public static bool Fills(Native.RECT w, Native.RECT screen, bool titled) => !titled && w.l <= screen.l && w.t <= screen.t && w.r >= screen.r && w.b >= screen.b;
}

/// Asks slow questions on a thread of its own. The volume and other windows can take seconds to answer, and the cat must not stand still for that.
/// The idea is from NeGitNeGel's pull request.
sealed class Asker : IDisposable
{
    volatile bool stop, game; volatile object loudness; volatile Exception failed;
    public float? Volume => loudness as float?;
    public bool Game => game;
    public Exception Failed => failed;
    public Asker(Func<float?> volume, Func<bool> fullscreen)
    {
        new Thread(() =>
        {
            try { while (!stop) { loudness = volume(); game = fullscreen(); Thread.Sleep(150); } } catch (Exception e) { failed = e; }
        }) { IsBackground = true, Name = "asker" }.Start();
    }
    public void Dispose() => stop = true;       // never waits: it may be stuck in a question right now
}
