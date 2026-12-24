using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using BepInEx;
using UnityEngine;

namespace WKRando;

internal static class DeathLinkHandler
{
    /* now, i know its not a big part of it, and this can go into the archipelagoclient.cs
    but also, that file is getting really big and annoying to navigate
    now i know its not that big
    but also like... its more navigable to find what you want if i go to a new file??
    why am i tryna justify myself lmao, i made this decision and you can change it if you dont like it */

    //TODO: FIX THIS MESS!!!!!
    // i forgot what i meant by mess oh yeah the buggy nature of this system

    // above is an archived transcription of the thought process of someone having a rough couple of days (or weeks). it is preserved for posterity. please enjoy
    private static Sprite _amnestyIcon;

    public static void Awake()
    {
        _amnestyIcon = APItems.SpriteFromPath("WKRando/Assets/Archipelago_Deathlink_Receive.png");
    }

    // how many deathlinks have arrived since the last one that killed us
    public static int DeathLinksSentSinceLast = 0;

    // another player died
    public static void ProcDeathlink(DeathLink deathLink)
    {
        var options = Plugin.ClientOptions;
        if (options.DeathlinkAmnesty < 1)
            options.DeathlinkAmnesty = 1;

        if (!options.Deathlink)
            return;

        Plugin.Logger.LogInfo("Starting Deathlink");

        // amnesty: only every nth deathlink actually kills
        DeathLinksSentSinceLast++;
        if (DeathLinksSentSinceLast < options.DeathlinkAmnesty)
        {
            Plugin.Logger.LogInfo("Deathlink caught by amnesty");
            CL_ProgressionManager.ShowUnlockPopup(
                _amnestyIcon,
                "Deathlink Stack Received",
                deathLink?.Cause ?? "Unknown Cause",
                new Color(0.4f, 0.1f, 0.1f)
            );
            return;
        }

        // always set it, so a deathlink with no cause doesn't reuse the last one's text
        ArchipelagoClient.DeathMessage = deathLink?.Cause ?? "Died to Archipelago Player";
        Plugin.Logger.LogInfo(
            $"Killing player because of deathlink {deathLink?.Source ?? "Some player"}, {deathLink?.Cause ?? "Unknown Cause"}"
        );
        ENT_Player.playerObject.Kill("deathlink", null);
        DeathLinksSentSinceLast = 0;
    }

    // we died, tell everyone else
    public static void LocalSendDeathLink(string reason)
    {
        var user = Plugin.ClientOptions.User;
        Plugin.Logger.LogInfo($"Died to {reason} As Player {user}");

        if (
            !Plugin.ClientOptions.Deathlink
            || ArchipelagoClient.Deathlinkservice == null
            || reason.IsNullOrWhiteSpace()
        )
        {
            Plugin.Logger.LogInfo("Not sending DeathLink: it's off or there's no reason");
            return;
        }

        if (user.IsNullOrWhiteSpace())
            user = "white knuckle player";

        ArchipelagoClient.Deathlinkservice.SendDeathLink(
            new DeathLink(user, $"{user}: {reason.ToLower()}")
        );
        Plugin.Logger.LogInfo("Successfully sent DeathLink");
    }
}
