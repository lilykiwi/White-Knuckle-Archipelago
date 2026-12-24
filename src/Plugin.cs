using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Archipelago.MultiClient.Net.Models;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HarmonyLib.Tools;
using UnityEngine;
using Logger = UnityEngine.Logger;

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

    private static Dictionary<string, ScoutedItemInfo> _nameToScoutedItem = new();

    public static float PopupSizeFactor = 2f;
}
