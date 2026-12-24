using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
    //This class replaces the directories that the game saves the game to with its own ones
    [HarmonyPatch]
    public class AlterStats
    {
        public static string SaveLocation = "Archipelago/rando_save.json";
        public static string BackupSaveLocation = "Archipelago/rando_save-backup.json";
        public static string ErrorBackupLocation = "Archipelago/rando_save-error-backup.json";
        public static string CrashBackupLocation = "Archipelago/rando_save-backup-crash.json";
        public static string QuitBackupLocation = "Archipelago/rando_save-backup-quit.json";

        public static void UpdateSaveLocationNames(string seedID)
        {
            SaveLocation = $"Archipelago/{seedID}_save.json";
            if (StatManager.hasLoaded)
                StatManager.instance.filePath = Path.Combine(
                    Application.persistentDataPath,
                    SaveLocation
                );
            BackupSaveLocation = $"Archipelago/{seedID}_save-backup.json";
            ErrorBackupLocation = $"Archipelago/{seedID}_save-error-backup.json";
            CrashBackupLocation = $"Archipelago/{seedID}_save-backup-crash.json";
            QuitBackupLocation = $"Archipelago/{seedID}_save-backup-quit.json";
        }

        [HarmonyPatch(typeof(StatManager), "Awake")]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(true, new CodeMatch(OpCodes.Ldstr, "wk_save.json"))
                .Repeat(matcher =>
                    matcher.SetInstruction(
                        new CodeInstruction(
                            OpCodes.Ldsfld,
                            AccessTools.Field(typeof(AlterStats), nameof(SaveLocation))
                        )
                    )
                )
                //.Start().MatchForward(true, new CodeMatch(OpCodes.Ldstr, "wk_save-backup.json"))
                //    .Repeat(matcher => matcher.SetInstruction(new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(AlterStats), nameof(BackupSaveLocation)))))
                //.Start().MatchForward(true, new CodeMatch(OpCodes.Ldstr, "save-error-backup.json"))
                //    .Repeat(matcher => matcher.SetInstruction(new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(AlterStats), nameof(ErrorBackupLocation)))))
                //.Start().MatchForward(true, new CodeMatch(OpCodes.Ldstr, "save-backup-crash.json"))
                //    .Repeat(matcher => matcher.SetInstruction(new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(AlterStats), nameof(CrashBackupLocation)))))
                //.Start().MatchForward(true, new CodeMatch(OpCodes.Ldstr, "save-backup-quit.json"))
                //    .Repeat(matcher => matcher.SetInstruction(new CodeInstruction(OpCodes.Ldsfld, AccessTools.Field(typeof(AlterStats), nameof(QuitBackupLocation)))))
                .InstructionEnumeration();
        }

        [HarmonyPatch(typeof(StatManager), "LoadStats")]
        static void Postfix(StatManager __instance)
        {
            Logger.LogInfo($"Save is at: {__instance.filePath}");
        }

        [HarmonyPatch(typeof(CL_Leaderboard), "CreateUserDataFromCurrentSession")]
        [HarmonyPrefix]
        static bool PreventOfflineScores(ref CL_Leaderboard.WK_Leaderboard_UserData __result)
        {
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(CL_GameManager), "Win")]
    class UnloadgMan
    {
        static void Prefix(CL_GameManager __instance)
        {
            //TODO: Check what the gametype actually does
            // only the Final goal needs a win, other goals trigger by reaching their area
            if (
                ArchipelagoClient.Connected
                && CL_GameManager.gameType == "campaign"
                && APOptions.GoalArea == "M6_Core_Outro_Eraser_01"
            )
            {
                ArchipelagoClient.Goal();
            }
        }
    }

    [HarmonyPatch(
        typeof(CL_LocalizationManager),
        "GetLocalization",
        new Type[] { typeof(string), typeof(string) }
    )]
    class PatchDeathmessage
    {
        static bool Prefix(ref string __result, object[] __args)
        {
            if ((string)__args[0] == "deathmessages" && (string)__args[1] == "deathlink")
            {
                __result = ArchipelagoClient.DeathMessage;
                return false;
            }

            if ((string)__args[0] == "deathmessages")
            {
                DeathLinkHandler.LocalSendDeathLink(
                    CL_LocalizationManager.currentLocalization.GetLine(
                        (string)__args[0],
                        (string)__args[1]
                    )
                );
            }

            return true;
        }
    }
}
