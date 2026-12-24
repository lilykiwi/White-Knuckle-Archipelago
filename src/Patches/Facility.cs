using System.Collections.Generic;
using System.Reflection.Emit;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Models;
using HarmonyLib;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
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
}
