using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using HarmonyLib;
using UnityEngine;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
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

    [HarmonyPatch(typeof(CL_AchievementManager))]
    class PatchAchievementManager()
    {
        [HarmonyPatch("GetAchievementValue")]
        static void Prefix(CL_AchievementManager __instance, object[] __args, ref bool __result)
        {
            Trace($"Checking Achievement: {(string)__args[0]}");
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
            if ((string)__args[0] != _lastFlag)
                Trace($"Checking for flag {__args[0]}");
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

    [HarmonyPatch]
    class PatchUnlocks
    {
        [HarmonyPatch(typeof(ProgressionUnlock), "CheckUnlock")]
        static bool Prefix(ProgressionUnlock __instance, ref bool __result)
        {
            Trace("CheckUnlock: " + __instance.name);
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
            Trace("HasProgressionUnlock: " + (string)__args[0]);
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
            Trace(__instance.authorizationTitle);
            Trace(__instance.flagOnUnlock);
            Trace(__instance.saveFlagOnUnlock);
            Trace(__instance.window.file.fileInfo.data);
            //Above loggers are for testing, maybe they'll add another one in the future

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
            Trace(__instance.name);
            if (APItems.TrinketUnlocks.TryGetValue(__instance.name, out var unlock))
            {
                __result = APOptions.EnableAllTrinkets || unlock;
                return false;
            }

            return true;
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
}
