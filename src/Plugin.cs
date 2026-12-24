using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HarmonyLib.Tools;
using UnityEngine;
using Logger = UnityEngine.Logger;
using Object = System.Object;

namespace WKRando;

[BepInPlugin("com.wuckle.concsumer.name", "WKRando", "1.0.0")]
[BepInProcess("White Knuckle.exe")]
public partial class Plugin : BaseUnityPlugin
{
    internal static new ManualLogSource Logger;

    public static int LoanAmount = 0;
    public static bool Loaded;

    public static CLOptions ClientOptions;

    private void Awake()
    {
        // Plugin startup logic
        Logger = base.Logger;

        var harmony = new Harmony("com.wuckle.concsumer.name");
        HarmonyFileLog.Enabled = true;

        if (!Directory.Exists($"{Application.persistentDataPath}\\Archipelago"))
        {
            Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "Archipelago"));
        }

        if (!File.Exists($"{Application.persistentDataPath}\\Archipelago\\ClientOptions.json"))
        {
            ClientOptions = new CLOptions();
            ClientOptions.SaveOptions();
        }
        else
        {
            ClientOptions = new CLOptions();
            ClientOptions.LoadOptions();
            ClientOptions ??= new CLOptions();
            if (ClientOptions?.ServerSeed != null && !ClientOptions.ServerSeed.IsNullOrWhiteSpace())
            {
                AlterStats.UpdateSaveLocationNames(ClientOptions.ServerSeed);
            }
        }

        DeathLinkHandler.Awake();

        harmony.PatchAll(Assembly.GetExecutingAssembly());

        Logger.LogInfo("Archipelago plugin Loaded");
    }

    //Handles all Update functions
    [HarmonyPatch(typeof(ENT_Player), "Update")]
    class PlayerUpdate
    {
        //Format is: (Limits on direction, required progressive region count, message upon being blocked/pushed back)
        private static readonly Dictionary<string, (Vector3, int, string)> RoomBlocks = new()
        {
            ["S3_BodyCavity_Entrance"] = (new Vector3(0, 10, 0), 999, ""),
            ["Campaign_Interlude_Duct_To_Abyss_01"] = (
                new Vector3(0, 0, 10),
                3,
                "Need Progressive Region count of 3!"
            ),
            ["Campaign_Interlude_Diver_To_Nest_SafeArea_01"] = (
                new Vector3(11.5f, 0, 0),
                4,
                "Need Progressive Region count of 4!"
            ),
        };

        static void Prefix(ENT_Player __instance)
        {
            ArchipelagoClient.Update();
            //Grab the level asset
            M_Level level = null;
            if (WorldLoader.instance != null)
            {
                if (WorldLoader.instance.GetCurrentLevel() != null)
                    level = WorldLoader.instance.GetCurrentLevel().GetLevel();
            }

            try
            {
                if (
                    ArchipelagoClient.Connected
                    && WorldLoader.instance != null
                    && level?.levelName == APOptions.GoalArea
                )
                {
                    ArchipelagoClient.Goal();
                }

                //Get current room
                if (
                    level != null
                    && APItems.RoomNameToAP.TryGetValue(level.levelName, out var roomID)
                )
                {
                    //Send AP item
                    if (!APItems.SentLocations.Contains(roomID))
                    {
                        APItems.SentLocations.Add(roomID);
                        ArchipelagoClient.TryQueueLocation(roomID);
                    }
                }
            }
            catch
            {
                // ignored
            }

            //Set perk count to the targeted AP Perk count
            int perkCount =
                __instance?.GetPerk("archipelago_debuff")?.stackAmount
                ?? -__instance?.GetPerk("archipelago_buff")?.stackAmount
                ?? 0;

            if (
                perkCount != APItems.TargetAPDebuffCount
                && __instance != null
                && !__instance.IsDead()
            )
            {
                Logger.LogInfo("Amount, Target: " + perkCount + ", " + APItems.TargetAPDebuffCount);

                __instance.RemovePerk("archipelago_buff");
                __instance.RemovePerk("archipelago_debuff");
                if (APItems.TargetAPDebuffCount > 0)
                {
                    __instance.AddPerk(
                        CL_AssetManager.GetPerkAsset("archipelago_debuff"),
                        APItems.TargetAPDebuffCount
                    );
                }
                else if (APItems.TargetAPDebuffCount != 0)
                {
                    __instance.AddPerk(
                        CL_AssetManager.GetPerkAsset("archipelago_buff"),
                        -APItems.TargetAPDebuffCount
                    );
                }
            }

            if (
                ClientOptions.DeathlinkAmnesty != 0
                && __instance != null
                && !__instance.IsDead()
                && DeathLinkHandler.DeathLinksSentSinceLast
                    != (__instance?.GetPerk("archipelago_amnesty")?.stackAmount ?? 0)
            )
            {
                __instance.RemovePerk("archipelago_amnesty");
                __instance.AddPerk(
                    CL_AssetManager.GetPerkAsset("archipelago_amnesty"),
                    DeathLinkHandler.DeathLinksSentSinceLast
                );
            }

            //Check if this room is in the blocked rooms, then limit height or x position or z position - vector math yay
            if (
                level != null
                && RoomBlocks.TryGetValue(level.levelName, out (Vector3, int, string) relB)
            )
            {
                if (relB.Item2 >= APItems.ProgressiveRegions)
                {
                    Vector3 relativeBlock = relB.Item1;
                    Vector3 relPos =
                        Quaternion.Inverse(level.spawnPosition.rotation)
                        * (
                            ENT_Player.playerObject.lastPlayerPosition
                            - level.spawnPosition.position
                        );
                    //Log the position to see what it is
                    //Logger.LogInfo($"Player Position: {ENT_Player.playerObject.lastPlayerPosition} \n " +
                    //               $"Room Position: {level.spawnPosition.position}\n" +
                    //               $"Difference: {relPos}");
                    if (relativeBlock.y != 0 && relPos.y > relativeBlock.y)
                    {
                        ENT_Player.playerObject.vel.y = 0;
                        ENT_Player.playerObject.curVel.y = 0;
                        ENT_Player.playerObject.lastVel.y = 0;
                    }

                    Vector3 relVel =
                        Quaternion.Inverse(level.spawnPosition.rotation)
                        * ENT_Player.playerObject.vel;

                    if (relativeBlock.x != 0 && relPos.x > relativeBlock.x)
                    {
                        if (Math.Sign(relVel.x) == Math.Sign(relativeBlock.x))
                        {
                            if (Math.Abs(relVel.x) < 0.5f)
                                ENT_Player.playerObject.vel +=
                                    Quaternion.Inverse(level.spawnPosition.rotation)
                                    * new Vector3(-0.5f, 0, 0)
                                    * Math.Sign(relativeBlock.x);
                            ENT_Player.playerObject.vel *= -1;
                            CL_GameManager.gMan.uiMan.header.ShowText(relB.Item3);
                        }
                    }
                    if (relativeBlock.z != 0 && relPos.z > relativeBlock.z)
                    {
                        if (Math.Sign(relVel.z) == Math.Sign(relativeBlock.z))
                        {
                            if (Math.Abs(relVel.z) < 0.5f)
                                ENT_Player.playerObject.vel +=
                                    Quaternion.Inverse(level.spawnPosition.rotation)
                                    * new Vector3(0, 0, -0.5f)
                                    * Math.Sign(relativeBlock.x);
                            ENT_Player.playerObject.vel *= -1;
                            CL_GameManager.gMan.uiMan.header.ShowText(relB.Item3);
                        }
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(ENT_Player), "InteractCheck")]
    class PlayerView
    {
        //Calls CheckViewed whenever the player is looking at anything that would produce a debug text and sphere
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            byte s = 31;
            return new CodeMatcher(instructions)
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Blt),
                    new CodeMatch(
                        OpCodes.Ldsfld,
                        AccessTools.Field(typeof(CL_UIManager), nameof(CL_UIManager.debug))
                    )
                )
                .ThrowIfInvalid(
                    $"Could not find the call to CL_UIManager::debug in ENT_Player.InteractCheck: {AccessTools.Field(typeof(CL_UIManager), nameof(CL_UIManager.debug))}"
                )
                .Advance(1)
                .Insert(
                    new CodeInstruction(OpCodes.Ldloc_S, s),
                    CodeInstruction.Call(typeof(PlayerView), nameof(CheckViewed))
                )
                .InstructionEnumeration();
        }

        private static string _previous;

        //Checks for what object the player is viewing, is currently used to send checks for Hadal Diver segments
        static void CheckViewed(InteractHit interactHit)
        {
#pragma warning disable Harmony003 // false alarm, this only reads
            string name = interactHit.collider.name;
#pragma warning restore Harmony003
            //if (_previous == "" || _previous != name)
            //{
            //    //Logger.LogInfo("Viewing: " + name);
            //    //_previous = name;
            //
            //}
            if (APItems.RoomNameToAP.TryGetValue(name, out long v))
            {
                if (APItems.SentLocations.Contains(v))
                {
                    ArchipelagoClient.TryQueueLocation(v);
                }
            }
        }
    }

    [HarmonyPatch(typeof(FacilityUpgrade), "IsOwned")]
    class AlterUpgradeCheck
    {
        static bool Prefix(FacilityUpgrade __instance, ref bool __result, object[] __args)
        {
            //Replaces the check in the save data for if a facility upgrade is available with the mod's info
            string facilityId = StatManager.saveData.GetFacility((string)__args[0]).id;
            if (
                APItems.FacilityDict.TryGetValue(facilityId, out Dictionary<string, bool> dict)
                && dict.TryGetValue(__instance.id, out var value)
            )
            {
                __result = value;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(SteamManager), "Update")]
    public class DisableSteamManager
    {
        static bool Prefix()
        {
            return false;
        }
    }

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

    [HarmonyPatch(typeof(UI_CapsuleButton), "CheckAchievement")]
    class PatchModeUIButtons
    {
        private static readonly Dictionary<string, string> areaChecker = new()
        {
            ["Mode Selection Button - Endless"] = "none",
            ["Mode Selection Button - Endless Underworks"] = "none",
            ["Mode Selection Button - Endless Superstructure"] = "none",
            ["Mode Selection Button - Silos"] = "ldc-silos-breakroom-totaltimesreached",
            ["Mode Selection Button - Pipeworks"] = "ldc-interlude-lockdown-totaltimesreached",
            ["Mode Selection Button - Habitation"] = "ldc-m3_shaft_safearea-totaltimesreached",
            ["Mode Selection Button - Abyss"] = "ldc-interlude-evacuation-totaltimesreached",
            ["Mode Selection Button - Nest"] = "hasvisited-interlude04",
            ["Mode Selection Button - Core"] = "hasvisited-interlude05",
            ["Mode Selection Button - Stub SB17"] = "ldc-interlude-evacuation-totaltimesreached",
            ["Mode Selection Button - Stub SB03"] = "hasvisited-interlude05",
        };

        private static readonly Dictionary<string, int> progressiveReqs = new()
        {
            ["Mode Selection Button - Endless"] = 4,
            ["Mode Selection Button - Endless Underworks"] = 1,
            ["Mode Selection Button - Endless Superstructure"] = 2,
            ["Mode Selection Button - Silos"] = 0,
            ["Mode Selection Button - Pipeworks"] = 1,
            ["Mode Selection Button - Habitation"] = 2,
            ["Mode Selection Button - Abyss"] = 3,
            ["Mode Selection Button - Nest"] = 4,
            ["Mode Selection Button - Core"] = 5,
            ["Mode Selection Button - Stub SB17"] = 2,
            ["Mode Selection Button - Stub SB03"] = 5,
        };

        static bool Prefix(UI_CapsuleButton __instance)
        {
            //Logger.LogInfo(__instance.name);
            if (APItems.ModeUnlocks.TryGetValue(__instance.name, out var flag))
            {
                if (
                    areaChecker.TryGetValue(__instance.name, out var area)
                    && progressiveReqs.TryGetValue(__instance.name, out var req)
                    && (
                        (
                            StatManager.GetTotalStatisticInt(area) > 0
                            && APItems.ProgressiveRegions >= req
                        ) || ClientOptions.UnlockAllEndlessModes
                    )
                )
                {
                    flag = true;
                }

                if ((Object)__instance.unlockIcon != (Object)null)
                    __instance.unlockIcon.gameObject.SetActive(!flag);
                if ((Object)__instance.group != (Object)null)
                {
                    __instance.group.interactable = flag;
                    __instance.group.alpha = flag ? 1f : 0.5f;
                }

                __instance.button.interactable = flag;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CL_AchievementManager))]
    class PatchAchievementManager()
    {
        [HarmonyPatch("GetAchievementValue")]
        static void Prefix(CL_AchievementManager __instance, object[] __args, ref bool __result)
        {
            Logger.LogInfo($"Checking Achievement: {(string)__args[0]}");
            __result = true;
        }
    }

    [HarmonyPatch(typeof(Cosmetic_Base), "IsUnlocked")]
    class PatchCosmeticBaseIsUnlocked
    {
        static bool Prefix(ref bool __result)
        {
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(CL_GameManager))]
    class ManageGameFlags
    {
        //[HarmonyPatch("SetGameFlag")]
        //static void Prefix(object[] __args)
        //{
        //    Logger.LogInfo($"Setting flag of name {__args[0]} with data {__args[2]}");
        //}

        private static string _lastFlag;
        private static readonly List<string> flags = [.. APItems.Flags.Keys];

        //Make sure that  "hasvisited-deadmans-handle" and "hasvisited-rotten-duct" are set active in the case that
        //unlockedduct is active

        [HarmonyPatch("HasActiveFlag")]
        static bool Prefix(object[] __args, ref bool __result)
        {
            //if ((string)__args[0] != _lastFlag)
            //    Logger.LogInfo($"Checking for flag {__args[0]}");
            _lastFlag = (string)__args[0];
            if (((string)__args[0])[..3] == "ACH" || flags.Contains((string)__args[0]))
            {
                __result = true;
                return false;
            }
            return true;
        }

        [HarmonyPatch("Start")]
        static void Prefix(CL_GameManager __instance)
        {
            List<string> flags1 = flags;
            foreach (StatManager.SaveData.SaveFlags f in StatManager.saveData.flags)
            {
                if (flags1.Contains(f.name))
                {
                    f.value = APItems.Flags[f.name];
                    flags1.Remove(f.name);
                }
            }
            foreach (string l in flags1)
            {
                StatManager.SaveData.SaveFlags f = new();
                f.name = l;
                f.value = true;
                f.data = "";
                StatManager.saveData.flags.Add(f);
            }
        }

        ///<summary>
        ///Updates all flags based off of existing dictionary data.
        ///</summary>
        public static void UpdateFlags()
        {
            if (CL_GameManager.gMan != null)
            {
                List<string> flags1 = APItems.Flags.Keys.ToList();
                foreach (StatManager.SaveData.SaveFlags f in StatManager.saveData.flags)
                {
                    if (flags1.Contains(f.name))
                    {
                        f.value = APItems.Flags[f.name];
                        flags1.Remove(f.name);
                    }
                }
                foreach (string l in flags1)
                {
                    StatManager.SaveData.SaveFlags f = new()
                    {
                        name = l,
                        value = APItems.Flags[l],
                        data = "",
                    };
                    StatManager.saveData.flags.Add(f);
                }
            }
        }

        public static void UpdateFlag(string flag)
        {
            foreach (StatManager.SaveData.SaveFlags f in StatManager.saveData.flags)
            {
                if (f.name == flag)
                {
                    f.value = APItems.Flags[flag];
                    return;
                }
            }
            StatManager.saveData.flags.Add(
                new StatManager.SaveData.SaveFlags()
                {
                    name = flag,
                    value = APItems.Flags[flag],
                    data = "",
                }
            );
        }
    }

    [HarmonyPatch(typeof(UI_FacilityMenu_Button), "Refresh")]
    class PatchMainMenuFacilityButtons
    {
        static string ToDescription(ScoutedItemInfo item, bool flag, string defaultClassification)
        {
            if (flag)
            {
                if (item.Player.Slot == ArchipelagoClient.Slot)
                {
                    return $"This is {item.ItemName} for {item.Player.Name} playing {item.ItemGame}";
                }

                return $"This is your {item.ItemName}";
            }

            return $"This item is classified as {defaultClassification} for some player in this multiworld";
        }

        static void Postfix(UI_FacilityMenu_Button __instance)
        {
            if (__instance == null)
                return;
            Logger.LogInfo("Facility menu upgrade: " + __instance.upgrade.name);
            if (!ArchipelagoClient.Connected)
            {
                __instance.tooltip.tip =
                    $"<color=red>DISCONNECTED\n</color>Connect to the archipelago server to purchase facility upgrades";
                __instance.lockRoot.SetActive(true);
                __instance.isLocked = true;
            }
            else
            {
                __instance.lockRoot.SetActive(false);
                __instance.isLocked = false;
                __instance.icon.gameObject.SetActive(true);
                bool flag = APOptions.ShowScoutedItemNames;
                if (
                    _nameToScoutedItem.TryGetValue(
                        "GLOBAL " + __instance.upgrade.name,
                        out var scoutedItem
                    )
                )
                {
                    switch (scoutedItem.Flags)
                    {
                        case ItemFlags.Advancement:
                            __instance.tooltip.tip =
                                $"<color=blue>Progression Item</color>\n{ToDescription(scoutedItem, flag, "progression")}";
                            __instance.icon.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Progression_Icon.png"
                            );
                            break;
                        case ItemFlags.NeverExclude:
                            __instance.tooltip.tip =
                                $"<color=purple>Useful Item</color>\n{ToDescription(scoutedItem, flag, "useful")}";
                            __instance.icon.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Icon.png"
                            );
                            break;
                        case ItemFlags.None:
                            __instance.tooltip.tip =
                                $"<color=grey>Filler Item</color>\n{ToDescription(scoutedItem, flag, "filler")}";
                            __instance.icon.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Filler_Icon.png"
                            );
                            break;
                        case ItemFlags.Trap:
                            __instance.tooltip.tip =
                                $"<color=red>Trap Item</color>\n{ToDescription(scoutedItem, flag, "a trap")}";
                            __instance.icon.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Trap_Icon.png"
                            );
                            break;
                    }

                    __instance.purchasedRoot.SetActive(
                        APItems.SentLocations.Contains(scoutedItem.LocationId)
                    );
                }
                else
                {
                    __instance.tooltip.tip = "This is an unknown archipelago item!";
                    __instance.icon.sprite = APItems.SpriteFromPath(
                        "WKRando/Assets/Archipelago_Icon.png"
                    );
                }

                if (
                    StatManager
                        .saveData.GetFacility(__instance.facility.id)
                        .GetUpgrade(__instance.upgrade.id)
                        ?.owned
                    ?? false
                )
                {
                    __instance.isSelected = true;
                    __instance.purchasedRoot.SetActive(true);
                }
                else
                {
                    __instance.isSelected = false;
                    __instance.purchasedRoot.SetActive(false);
                    if (
                        !__instance.isLocked
                        && __instance.upgrade.cost
                            > StatManager.saveData.GetRoachBankByID("campaign").value
                    )
                    {
                        __instance.tooltip.tip =
                            "<color=red>CANNOT AFFORD\n</color>\n" + __instance.tooltip.tip;
                        __instance.expensiveRoot.gameObject.SetActive(true);
                        __instance.icon.gameObject.SetActive(false);
                        __instance.isLocked = true;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(FacilityMenu), "FillUpgrades")]
    class PatchScoutFromFacilityMenu
    {
        static void Prefix(FacilityMenu __instance)
        {
            if (!ArchipelagoClient.Connected)
                return;

            List<long> locationsToScout = [];
            List<string> upgradeNames = [];
            foreach (FacilityUpgrade n in __instance.globalFacility.upgrades)
            {
                Logger.LogInfo("Detected Global Upgrade " + n.id);
                if (
                    APItems.FullFacilityUpgradetoAP.TryGetValue($"GLOBAL {n.id}", out long location)
                )
                {
                    locationsToScout.Add(location);
                    upgradeNames.Add($"GLOBAL {n.id}");
                }
            }

            UpdateScoutedItems(locationsToScout, upgradeNames);
        }
    }

    public static async void UpdateScoutedItems(
        List<long> locationsToScout,
        List<string> upgradeNames
    )
    {
        try
        {
            List<ScoutedItemInfo> descriptions = await ArchipelagoClient.ScoutItemDescriptionFromID(
                [.. locationsToScout],
                APOptions.ShowScoutedItemNames
            );
            for (int i = 0; i < upgradeNames.Count; i++)
            {
                if (descriptions[i] == null)
                    continue; // nothing came back for this one
                if (!_nameToScoutedItem.TryGetValue(upgradeNames[i], out ScoutedItemInfo info))
                    _nameToScoutedItem.Add(upgradeNames[i], descriptions[i]);
                else if (info != descriptions[i])
                {
                    _nameToScoutedItem.Remove(upgradeNames[i]);
                    _nameToScoutedItem.Add(upgradeNames[i], descriptions[i]);
                }
            }
        }
        catch (Exception e)
        {
            Logger.LogError(e.ToString());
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

    [HarmonyPatch]
    class PatchUnlocks
    {
        [HarmonyPatch(typeof(ProgressionUnlock), "CheckUnlock")]
        static bool Prefix(ProgressionUnlock __instance, ref bool __result)
        {
            //Logger.LogInfo("CheckUnlock: " + __instance.name);
            bool state = APItems.ProgressionUnlocks[__instance.id];
            __instance.state = state;
            if (CL_GameManager.gMan != null)
                CL_GameManager.SetGameFlag("unlock_" + __instance.name, state);
            __result = state;
            return false;
        }

        [HarmonyPatch(typeof(CL_ProgressionManager), "HasProgressionUnlock")]
        [HarmonyPrefix]
        static bool Prefix(CL_ProgressionManager __instance, ref bool __result, object[] __args)
        {
            //Logger.LogInfo("HasProgressionUnlock: " + (string)__args[0]);
            __result =
                CL_ProgressionManager.progressionDict != null
                && CL_ProgressionManager.progressionDict.ContainsKey((string)__args[0])
                && CL_ProgressionManager.progressionDict[(string)__args[0]].CheckUnlock();
            return false;
        }
    }

    [HarmonyPatch(typeof(App_PerkPage), "CheckIronKnuckle")]
    class PatchPerksPage
    {
        static bool Prefix(App_PerkPage __instance)
        {
            string level = WorldLoader.instance.GetCurrentLevel().GetLevel().levelName;
            int unlock = APItems.ProgressivePerkUnlocks;

            if (
                level
                    is "Campaign_Interlude_Silo_To_Pipeworks_01"
                        or "Campaign_Interlude_Sink_To_Pipeworks_01"
                    & unlock < 1
                || level is "M3_Habitation_Shaft_Intro" or "Campaign_Interlude_Chute_To_Habitation"
                    & unlock < 2
                || level is "Campaign_Interlude_Abyss_To_Nest_01_SafeArea" & unlock < 3
            )
            {
                __instance.window.os.messageManager.CreateMessage(
                    new Message_Manager.Message_Packet()
                    {
                        type = "default",
                        closeText = "Quit",
                        closeFunction = __instance.window.CloseApp,
                        message =
                            $"Perks for this sector are disabled by Archipelago!\nCurrent progressive perk count is {APItems.ProgressivePerkUnlocks}",
                        screenPos = new Vector2(0.0f, 0.0f),
                    }
                );
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(App_Unlocker))]
    class PatchShortcutUnlock
    {
        [HarmonyPatch("Start")]
        static void Postfix(App_Unlocker __instance)
        {
            /*Logger.LogInfo(__instance.authorizationTitle);
            Logger.LogInfo(__instance.flagOnUnlock);
            Logger.LogInfo(__instance.saveFlagOnUnlock);
            Logger.LogInfo(__instance.window.file.fileInfo.data);*/
            //Above commented out loggers are for testing, maybe they'll add another one in the future

            __instance.password =
                "impossible passcode uwu you can't unlock this no matter what you do!";
            if (
                __instance.saveFlagOnUnlock == "unlockedsink"
                    & APItems.ProgressionUnlocks["r_shortcut_tangledsink"]
                || __instance.window.file.fileInfo.data.Split(",")[0].Split(":")[1] == "chutecode"
                    & APItems.ProgressionUnlocks["r_shortcut_expulsionchute"]
            )
            {
                __instance.authorizationCost = 0;
                __instance.CheckAuthorize();
            }
        }
    }

    [HarmonyPatch(typeof(Trinket), "IsUnlocked")]
    class PatchTrinketUnlock
    {
        static bool Prefix(Trinket __instance, ref bool __result)
        {
            Logger.LogInfo(__instance.name);
            if (APItems.TrinketUnlocks.TryGetValue(__instance.name, out var unlock))
            {
                __result = APOptions.EnableAllTrinkets || unlock;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(UI_TrinketPicker))]
    class PatchPips
    {
        //Changes the logic for if you can use the trinket to use the value of TrinketSlots instead
        [HarmonyPatch("UpdateTrinketActivation")]
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Ldc_I4_0),
                    new CodeMatch(OpCodes.Stloc_0),
                    new CodeMatch(OpCodes.Ldc_I4_1),
                    new CodeMatch(OpCodes.Stloc_1)
                )
                .Advance(2)
                .SetInstruction(
                    new CodeInstruction(
                        OpCodes.Ldsfld,
                        AccessTools.Field(typeof(APItems), nameof(APItems.TrinketSlots))
                    )
                )
                .InstructionEnumeration();
        }

        //Extra failsafe
        [HarmonyPatch("UpdatePips")]
        static void Prefix(object[] __args)
        {
            __args[0] = APItems.TrinketSlots;
        }

        [HarmonyPatch("ReloadTrinkets")]
        [HarmonyTranspiler]
        static IEnumerable<CodeInstruction> DisableBindingRenders(
            IEnumerable<CodeInstruction> instructions
        )
        {
            return new CodeMatcher(instructions)
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Ldarg_0),
                    new CodeMatch(OpCodes.Ldfld),
                    new CodeMatch(OpCodes.Ldfld),
                    new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(TrinketList), "bindings"))
                )
                .Advance(1)
                .SetInstruction(new CodeInstruction(OpCodes.Ldnull))
                .RemoveInstructions(2)
                .InstructionEnumeration();
        }
    }

    [HarmonyPatch(typeof(Item))]
    class RemoveUnlockPopup
    {
        [HarmonyPatch("SendUnlockMessage")]
        static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(CL_GameManager), "PlayerDistance")]
    class PatchDoor
    {
        static void Prefix(CL_GameManager __instance)
        {
            //Logger.LogInfo("Door: " + __instance.name);
            //return WorldLoader.instance.GetCurrentLevel().GetLevel().levelName != "Campaign_Interlude_Diver_To_Nest_SafeArea_01";
        }
    }

    //Blocks the buttons of these regions from being interacted with if their region is not found
    [HarmonyPatch(typeof(CL_Button), "Interact", [])]
    class PatchFacilityButtons
    {
        static bool Prefix(CL_Button __instance)
        {
            Logger.LogInfo("Button: " + __instance.name);
            bool ret = true;
            string currLvl = WorldLoader.instance.GetCurrentLevel().GetLevel().levelName;
            int reg = APItems.ProgressiveRegions;
            Logger.LogInfo("Current Progressive Region Count: " + reg);

            if (
                reg < 1
                && (
                    currLvl == "Campaign_Interlude_Silo_To_Pipeworks_01"
                        && __instance.name == "Button.002"
                    || currLvl == "Campaign_Interlude_Sink_To_Pipeworks_01"
                        && __instance.name == "Prop_Button_02_Switch.01"
                )
            )
            {
                ret = false;
            }

            if (
                reg < 2
                && (
                    currLvl == "M3_Habitation_Shaft_Intro"
                        && __instance.name == "Prop_Button_03_Door"
                    || currLvl == "Campaign_Interlude_Chute_To_Habitation"
                        && __instance.name == "Prop_Button_04"
                )
            )
            {
                ret = false;
            }

            if (
                reg < 3
                && currLvl == "Campaign_Interlude_Habitation_To_Abyss_01"
                && __instance.name == "Prop_Button_03.01"
            )
            {
                ret = false;
            }

            ret =
                !(
                    reg < 4 & currLvl == "Campaign_Interlude_Abyss_To_Nest_01_SafeArea"
                    && __instance.name == "Prop_Button_03"
                ) && ret;
            if (!ret)
            {
                CL_GameManager.gMan.uiMan.header.ShowText(
                    $"You have a progressive region count of {reg}"
                );
            }
            return ret;
        }
    }

    [HarmonyPatch(typeof(StatManager.SaveData.Facility), "HasUpgrade")]
    class Force20RoachConditional
    {
        static bool Prefix(ref bool __result, object[] __args)
        {
            if ((string)__args[0] == "UPG_Global_StartingRoaches_T3")
            {
                __result = true;
                return false;
            }

            return true;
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

    [HarmonyPatch(typeof(App_FrequencyUnlocker), "Update")]
    class PatchHadalUnlock
    {
        static void Prefix(App_FrequencyUnlocker __instance)
        {
            if (APItems.ProgressionUnlocks["r_shortcut_hadaldiver"])
            {
                __instance.currentFrequency = __instance.targetFrequency;
                __instance.currentAmplitude = __instance.targetPhase;
            }
        }
    }

    [HarmonyPatch(typeof(FacilityUpgrade), "Purchase", typeof(StatManager.SaveData.Facility))]
    class PatchPurchase
    {
        //Sends the check from the facility upgrade purchase to the client
        static void Prefix(FacilityUpgrade __instance, object[] __args)
        {
            long APID = APItems.FullFacilityUpgradetoAP[
                $"{((StatManager.SaveData.Facility)__args[0]).id} {__instance.id}"
            ];
            ArchipelagoClient.TryQueueLocation(APID);
        }
    }

    //Initializes the custom perks
    [HarmonyPatch(typeof(CL_AssetManager), "Initialize")]
    class PatchPerks
    {
        static void Postfix()
        {
            CL_AssetManager.baseDatabase.perkAssets.AddRange([
                CustomPerks.ApBuff(),
                CustomPerks.ApDebuff(),
                CustomPerks.AmnestyStack(),
            ]);
        }
    }

    private static Dictionary<string, ScoutedItemInfo> _nameToScoutedItem = new();

    [HarmonyPatch(typeof(App_Facility_Card), "CheckLock")]
    class PatchPerkRefresh
    {
        static string toDescription(ScoutedItemInfo item, bool flag, string defaultClassification)
        {
            if (flag)
            {
                if (item.Player.Slot == ArchipelagoClient.Slot)
                {
                    return $"This is {item.ItemName} for {item.Player.Name} playing {item.ItemGame}";
                }

                return $"This is your {item.ItemName}";
            }

            return $"This item is classified as {defaultClassification} for some player in this multiworld";
        }

        static bool Prefix(App_Facility_Card __instance)
        {
            if (!ArchipelagoClient.Connected)
            {
                __instance.lockedObject.SetActive(true);
                __instance.tooltip.tip =
                    "<color=red>LOCKED\nDisconnected from Archipelago!</color>\nConnect to purchase upgrades!";
                __instance.locked = true;
            }
            else
            {
                __instance.lockedObject.SetActive(false);
                __instance.locked = false;
                if (
                    _nameToScoutedItem != null
                    && _nameToScoutedItem.TryGetValue(
                        $"{__instance.facility.id} {__instance.upgrade.id}",
                        out ScoutedItemInfo info
                    )
                )
                {
                    __instance.art.gameObject.SetActive(true);
                    bool flag = APOptions.ShowScoutedItemNames;
                    switch (info.Flags)
                    {
                        case ItemFlags.Advancement:
                            __instance.tooltip.tip =
                                $"<color=blue>Progression Item</color>\n{toDescription(info, flag, "progression")}";
                            __instance.art.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Progression_Icon.png"
                            );
                            break;
                        case ItemFlags.NeverExclude:
                            __instance.tooltip.tip =
                                $"<color=purple>Useful Item</color>\n{toDescription(info, flag, "useful")}";
                            __instance.art.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Icon.png"
                            );
                            break;
                        case ItemFlags.None:
                            __instance.tooltip.tip =
                                $"<color=grey>Filler Item</color>\n{toDescription(info, flag, "filler")}";
                            __instance.art.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Filler_Icon.png"
                            );
                            break;
                        case ItemFlags.Trap:
                            __instance.tooltip.tip =
                                $"<color=red>Trap Item</color>\n{toDescription(info, flag, "a trap")}";
                            __instance.art.sprite = APItems.SpriteFromPath(
                                "WKRando/Assets/Archipelago_Trap_Icon.png"
                            );
                            break;
                    }

                    __instance.purchasedObject.SetActive(
                        APItems.SentLocations.Contains(info.LocationId)
                    );
                }
                else
                {
                    __instance.tooltip.tip = "Some archipelago item probably (scouting failed :( )";
                }
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(App_FacilitySlotHolder), "Start")]
    class PatchSlotHolder
    {
        //Makes the archipelago client request all
        static void Prefix(App_FacilitySlotHolder __instance)
        {
            if (!ArchipelagoClient.Connected || __instance.window == null)
                return;
            Logger.LogInfo("Attempting to scout facility upgrades");
            Facility facilityAsset = CL_AssetManager.GetFacilityAsset(
                __instance.window.os.worldInterface.facilityID
            );
            Facility globalFacility = __instance.globalFacility;
            List<long> locationsToScout = [];
            List<string> upgradeNames = [];
            foreach (FacilityUpgrade n in facilityAsset.GetUpgrades())
            {
                if (
                    APItems.FullFacilityUpgradetoAP.TryGetValue(
                        $"{facilityAsset.id} {n.id}",
                        out long location
                    )
                )
                {
                    locationsToScout.Add(location);
                    upgradeNames.Add($"{facilityAsset.id} {n.id}");
                }
            }

            foreach (FacilityUpgrade n in globalFacility.GetUpgrades())
            {
                Logger.LogInfo("Detected Global Upgrade " + n.id);
                if (
                    APItems.FullFacilityUpgradetoAP.TryGetValue($"GLOBAL {n.id}", out long location)
                )
                {
                    locationsToScout.Add(location);
                    upgradeNames.Add($"GLOBAL {n.id}");
                }
            }

            List<ScoutedItemInfo> descriptions = Task.Run(async () =>
                    await ArchipelagoClient.ScoutItemDescriptionFromID(
                        locationsToScout.ToArray(),
                        APOptions.ShowScoutedItemNames
                    )
                )
                .GetAwaiter()
                .GetResult();

            for (int i = 0; i < upgradeNames.Count; i++)
            {
                if (descriptions[i] == null)
                    continue; // nothing came back for this one
                if (!_nameToScoutedItem.TryGetValue(upgradeNames[i], out ScoutedItemInfo info))
                    _nameToScoutedItem.Add(upgradeNames[i], descriptions[i]);
                else if (info != descriptions[i])
                {
                    _nameToScoutedItem.Remove(upgradeNames[i]);
                    _nameToScoutedItem.Add(upgradeNames[i], descriptions[i]);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ENV_Vendor_Disk), "Update")]
    class PatchDiskVendorCost
    {
        static void Prefix(ENV_Vendor_Disk __instance)
        {
            if (ClientOptions.FreeDiskVendors && __instance.cost != 0)
            {
                __instance.cost = 0;
            }
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Start")]
    class PatchChallengeChecks
    {
        static void Prefix()
        {
            if (!ArchipelagoClient.Connected)
                return;
            ChallengeQueue();
        }

        static void ChallengeQueue()
        {
            foreach (var t1 in CL_AssetManager.GetFullCombinedAssetDatabase().gamemodeAssets)
            {
                if (t1.gamemodeModule.GetType() == typeof(GamemodeModule_Challenge))
                {
                    foreach (var t in ((GamemodeModule_Challenge)t1.gamemodeModule).medals)
                    {
                        if (t.scoreRequirement < 1f)
                        {
                            t.scoreRequirement = 1f;
                        }
                    }
                }
            }

            foreach (
                M_Gamemode mode in CL_AssetManager.GetFullCombinedAssetDatabase().gamemodeAssets
            )
            {
                int rank = ChallengeMode.GetMedalRankFromGamemode(mode);
                for (int i = 0; i < rank; rank--)
                {
                    Logger.LogInfo($"Detected medal: {mode.gamemodeName} rank {rank}");
                    if (
                        APItems.ChallengeMedaltoAPID.TryGetValue(
                            $"{mode.gamemodeName} {rank}",
                            out long id
                        ) && !APItems.SentLocations.Contains(id)
                    )
                    {
                        ArchipelagoClient.TryQueueLocation(id);
                    }
                }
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

    //Removes almost all base game unlock popups
    [HarmonyPatch]
    class PatchUnlockPopups
    {
        [HarmonyPatch(typeof(Item), "SendUnlockMessage")]
        [HarmonyPrefix]
        static bool RemoveItemProgressPopup()
        {
            return false;
        }

        [HarmonyPatch(typeof(CL_ProgressionManager), "UpdateUnlocks")]
        [HarmonyPrefix]
        static bool RemoveProgressionPopups()
        {
            return false;
        }
    }

    public static float PopupSizeFactor = 2f;

    [HarmonyPatch(typeof(UI_ProgressionPopup), "Awake")]
    class PatchPopupSize
    {
        private static Vector2 _base_anchoredPosition = new();

        static bool Prefix(UI_ProgressionPopup __instance)
        {
            __instance.rectTransform = __instance.GetComponent<RectTransform>();
            if (_base_anchoredPosition == new Vector2())
                _base_anchoredPosition = __instance.rectTransform.anchoredPosition;
            __instance.rectTransform.anchoredPosition =
                _base_anchoredPosition
                + new Vector2(
                    __instance.rectTransform.sizeDelta.x * (PopupSizeFactor - 1f) / 2f,
                    -__instance.rectTransform.sizeDelta.y * (PopupSizeFactor - 1f) / 2f
                );
            __instance.rootPositon = __instance.rectTransform.anchoredPosition;
            __instance.rectTransform.localScale = new Vector2(PopupSizeFactor, PopupSizeFactor);
            __instance.hidePositionOffset += new Vector2(0, 64f * (PopupSizeFactor - 1f));

            if (!__instance.animateOnPopup)
                return false;

            __instance.rectTransform.anchoredPosition =
                __instance.rootPositon + __instance.hidePositionOffset;
            return false;
        }
    }

    //Prevents any scores from being uploaded to steam
    [HarmonyPatch(typeof(SteamManager))]
    class PatchSteamUpload { }

    [HarmonyPatch(typeof(M_Level), "GetSpawnChance")]
    class PatchRoomSpawnChancesOld
    {
        static void Postfix(M_Level __instance, ref float __result)
        {
            //if (__instance.spawnSettings.useProgressionUnlock)
            //{
            //    Logger.LogInfo($"Room {__instance.levelName} checking for unlock: {__instance.spawnSettings.unlockName}");
            //}
            // TryGetValue so rooms the mod doesn't know yet don't crash generation
            if (
                APItems.RoomNameToAP.TryGetValue(__instance.levelName, out long id)
                && APItems.SentLocations.Contains(id)
            )
                return;
            __result *= ClientOptions.UnsentRoomWeightMultiplier;
        }
    }

    [HarmonyPatch]
    class PatchRoomSpawnChances
    {
        // find it by name, the number on the end changes with game updates
        static MethodBase TargetMethod()
        {
            return AccessTools
                .GetDeclaredMethods(typeof(M_Subregion))
                .Single(m => m.Name.Contains("g__RefillPoolIfEmpty"));
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Callvirt),
                    new CodeMatch(OpCodes.Ldfld),
                    new CodeMatch(OpCodes.Ldarg_1),
                    new CodeMatch(OpCodes.Ldc_I4_1),
                    new CodeMatch(OpCodes.Ldc_R4)
                )
                .Advance(1)
                .RemoveInstruction()
                .ThrowIfInvalid("Could not find matching code for M_Subregion RefillPoolIfEmpty")
                .Advance(1)
                .RemoveInstructions(2)
                .SetInstruction(
                    CodeInstruction.Call(typeof(PatchRoomSpawnChances), nameof(PatchedRandomCheck))
                )
                //Repeats the actions again
                .MatchForward(
                    false,
                    new CodeMatch(OpCodes.Callvirt),
                    new CodeMatch(OpCodes.Ldfld),
                    new CodeMatch(OpCodes.Ldarg_1),
                    new CodeMatch(OpCodes.Ldc_I4_1),
                    new CodeMatch(OpCodes.Ldc_R4)
                )
                .Advance(1)
                .RemoveInstruction()
                .ThrowIfInvalid("Could not find matching code for M_Subregion RefillPoolIfEmpty")
                .Advance(1)
                .RemoveInstructions(2)
                .SetInstruction(
                    CodeInstruction.Call(typeof(PatchRoomSpawnChances), nameof(PatchedRandomCheck))
                )
                .InstructionEnumeration();
        }

        public static bool PatchedRandomCheck(M_Level level, ref PcgRandom rng)
        {
            SpawnTable.SpawnSettings SSettings = level.spawnSettings;
            //if (SSettings.useProgressionUnlock)
            //{
            //    Logger.LogInfo($"Room {level.levelName} checking for unlock: {SSettings.unlockName}");
            //} else if (SSettings.useFlags)
            //{
            //    Logger.LogInfo($"Room {level.levelName} checking for flag: {SSettings.flagWhitelist.Join()}");
            //}
            float num = rng.NextF(); //NextF produces a float from 0 to 1, the seemingly best way to increase
            float spawnChance = SSettings.GetEffectiveSpawnChance();
            if (
                APItems.RoomNameToAP.TryGetValue(level.levelName, out long l)
                && APItems.SentLocations.Contains(l)
            )
            {
                spawnChance *= ClientOptions.UnsentRoomWeightMultiplier;
            }
            if (spawnChance <= num)
                return false;
            SSettings.OnSpawn();
            return true;
        }
    }

    [HarmonyPatch(typeof(SpawnTable.SpawnSettings), "GetEffectiveSpawnChance")]
    class TestSpawnChance
    {
        static void Prefix(SpawnTable.SpawnSettings __instance)
        {
            //if(__instance.useFlags)
            //Logger.LogInfo($"Spawntable name:{__instance.unlockName} Checks blacklist: {__instance.flagBlacklist.Join()} Checks Whitelist: {__instance.flagWhitelist.Join()}");
        }
    }

    // contains all information that will be written to in the client
    // stored in the datastorage path in a json format
    // C:\Users\X\AppData\LocalLow\Dark Machine\White Knuckle\Archipelago\ClientOptions.json
    // file only appears if its detected to be missing during awake
}
