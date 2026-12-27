using System;
using System.Linq;
using Microsoft.Win32;

/// Keeps the cat out of screenshots and recordings, while it stays on the real screen.
static class Capture
{
    /// Windows can only do this since version 2004. Before that it would leave a black box, so there we don't try.
    public static bool Can(int build) => build >= 19041;
    public static bool Works()
    {
        if (!Can(Environment.OSVersion.Version.Build)) return false;
        using (var l = new Layer(false)) return Native.SetWindowDisplayAffinity(l.Handle, 0x11);
    }

    static readonly string[] Talkers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "zoom", "cpthost", "ms-teams", "teams", "msteams", "discord", "slack", "skype", "whatsapp", "telegram", "webex", "ciscocollabhost", "atmgr" };
    /// True for programs people have calls in. Recorders use the microphone too, and they must not count.
    /// `app` is how Windows writes it down: a path with # for \, or the name of a Store app such as "MSTeams_8wekyb3d8bbwe".
    public static bool Talker(string app)
    {
        string n = app.Substring(app.LastIndexOf('#') + 1).ToLowerInvariant(); if (n.EndsWith(".exe")) n = n.Substring(0, n.Length - 4);
        n = n.Split('_')[0]; string last = n.Substring(n.LastIndexOf('.') + 1);
        return Talkers.Contains(n) || Talkers.Any(t => last == t || last == t + "desktop");
    }

    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    /// Is such a program using the microphone or the camera now? Windows keeps this list for its own privacy page. Nothing is listened to.
    public static bool InCall()
    {
        try { return new[] { "microphone", "webcam" }.Any(d => Busy(Store + d, false) || Busy(Store + d + @"\NonPackaged", true)); }
        catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException) { return false; }
    }
    static bool Busy(string path, bool file)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(path))
            return k != null && k.GetSubKeyNames().Where(Talker).Any(n => { using (var a = k.OpenSubKey(n)) return a?.GetValue("LastUsedTimeStart") is long from && from > 0 && a.GetValue("LastUsedTimeStop") is long to && to == 0 && (!file || Runs(n)); });
    }
    /// After a crash the list can say "in use" for ever.
    static bool Runs(string app)
    {
        var all = System.Diagnostics.Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(app.Substring(app.LastIndexOf('#') + 1)));
        foreach (var p in all) p.Dispose(); return all.Length > 0;
    }
}
