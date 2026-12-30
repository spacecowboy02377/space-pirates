using System;
using System.IO;
using Solar;

// Only exercise the preflight path. No UnityEditor or native engine call may run here.
static class EditorGuard
{
    static void Reject(string dataPath, string[] args, bool batch)
    {
        try { SmokePlayer.Workspace(dataPath, args, batch); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Unsafe project accepted: " + dataPath);
    }

    public static void Main()
    {
        Action build = SmokePlayer.Build;
        string[] optIn = { "Unity.exe", "--solar-player-smoke" };
        string work = Directory.GetCurrentDirectory();
        string assets = Directory.CreateDirectory(Path.Combine(work, "Project", "Assets")).FullName;
        Reject(assets, optIn, true);
        File.WriteAllText(Path.Combine(work, ".solar-player-smoke"), "");
        Reject(assets, optIn, false);
        Reject(assets, new[] { "Unity.exe" }, true);
        Reject(assets, new[] { "Unity.exe", optIn[1], optIn[1] }, true);
        Reject(Path.Combine(work, "Unity", "Assets"), optIn, true);
        if (SmokePlayer.Workspace(assets, optIn, true) != work || build == null)
            throw new InvalidOperationException("Opt-in workspace rejected");
        Console.WriteLine("  OK editor preflight: only a marked batch build in a project copy");
    }
}
