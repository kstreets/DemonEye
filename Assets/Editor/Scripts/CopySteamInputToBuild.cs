using System.IO;
using Microsoft.Win32;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Steam reads the Steam Input action manifest from the installed game, so it ships next to the exe.
// Steamworks (Application > Steam Input) points at SteamInput/game_actions_4101300.vdf.
public class CopySteamInputToBuild : IPostprocessBuildWithReport {
    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report) {
        string source = Path.Combine(Application.dataPath, "..", "SteamInput");
        string destination = Path.Combine(Path.GetDirectoryName(report.summary.outputPath), "SteamInput");
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source, "*.vdf")) {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        }

        // Steam's binding screen reads the actions from its controller_config folder while layouts are being authored. Steam needs a restart to see it.
        // Off while Steam Input is off for launch (Game.Input.cs), so this machine matches what players have.
        // string steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        // if (steamPath == null) return;
        // const string actionsFile = "game_actions_4101300.vdf";
        // File.Copy(Path.Combine(source, actionsFile), Path.Combine(steamPath, "controller_config", actionsFile), overwrite: true);
    }
}
