using System.Threading.Tasks;
using HarmonyLib;

namespace WKRando;

public partial class Plugin
{
    [HarmonyPatch(typeof(SteamManager), "Update")]
    public class DisableSteamManager
    {
        static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(SteamManager), "Update")]
    class DisableSteamLeaderboardUploads
    {
        static bool Prefix()
        {
            return false;
        }
    }

    //Prevents any scores from being uploaded to steam
    [HarmonyPatch(typeof(SteamManager.SteamLeaderboardApi), "PlaceScore")]
    class PatchSteamUpload
    {
        static bool Prefix(ref Task<(bool, Task)> __result)
        {
            // the game awaits this, so hand back a finished "nothing uploaded" result
            __result = Task.FromResult((false, Task.CompletedTask));
            return false;
        }
    }
}
