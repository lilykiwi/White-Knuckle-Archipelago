using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object = System.Object;

namespace WKRando;

public partial class Plugin
{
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
            Trace(__instance.name);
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

    [HarmonyPatch(typeof(Item))]
    class RemoveUnlockPopup
    {
        [HarmonyPatch("SendUnlockMessage")]
        static bool Prefix()
        {
            return false;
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
}
