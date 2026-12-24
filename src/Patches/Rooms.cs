using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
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
                    Trace($"Player Position: {ENT_Player.playerObject.lastPlayerPosition} \n " +
                        $"Room Position: {level.spawnPosition.position}\n" +
                        $"Difference: {relPos}");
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

    [HarmonyPatch(typeof(CL_GameManager), "PlayerDistance")]
    class PatchDoor
    {
        static void Prefix(CL_GameManager __instance)
        {
            Trace("Door: " + __instance.name);
            //return WorldLoader.instance.GetCurrentLevel().GetLevel().levelName != "Campaign_Interlude_Diver_To_Nest_SafeArea_01";
        }
    }

    //Blocks the buttons of these regions from being interacted with if their region is not found
    [HarmonyPatch(typeof(CL_Button), "Interact", [])]
    class PatchFacilityButtons
    {
        static bool Prefix(CL_Button __instance)
        {
            Trace("Button: " + __instance.name);
            bool ret = true;
            string currLvl = WorldLoader.instance.GetCurrentLevel().GetLevel().levelName;
            int reg = APItems.ProgressiveRegions;
            Trace("Current Progressive Region Count: " + reg);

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
                && !APItems.SentLocations.Contains(l)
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
            if (__instance.useFlags)
                Trace($"Spawntable name:{__instance.unlockName} Checks blacklist: {__instance.flagBlacklist.Join()} Checks Whitelist: {__instance.flagWhitelist.Join()}");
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
}
