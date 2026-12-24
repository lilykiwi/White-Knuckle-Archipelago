using System.IO;
using UnityEngine;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
    public class APOptions
    {
        public static int StartingDebuffs = 10;
        public static int StartingTrinketSlots = 1;
        public static bool EnableAllTrinkets;
        public static string GoalArea = "M5_Nest_Trough_Ending_01";
        public static bool ChallengesEnabled;
        public static bool ShowScoutedItemNames;

        public static void SetGoalArea(int i)
        {
            switch (i)
            {
                case 1:
                    GoalArea = "Campaign_Interlude_Silo_To_Pipeworks_01";
                    return;
                case 2:
                    GoalArea = "M3_Habitation_Shaft_Intro";
                    return;
                case 3:
                    GoalArea = "Campaign_Interlude_Habitation_To_Abyss_01";
                    return;
                case 4:
                    GoalArea = "Campaign_Interlude_Abyss_To_Nest_01_SafeArea";
                    return;
                case 5:
                    GoalArea = "Campaign_Interlude_Nest_To_Core_01_SafeArea";
                    return;
                case 6:
                    GoalArea = "M6_Core_Outro_Eraser_01";
                    return;
            }
        }

        public static void UnlockChallenges()
        {
            ChallengesEnabled = true;
        }
    }

    public class CLOptions
    {
        public bool Deathlink = false; // need to be simple fields for jsonutility to work
        public int DeathlinkAmnesty = 0; // if you need to change that they have get/set youd need to move to a different json library
        public bool FreeDiskVendors = false;
        public bool UnlockAllEndlessModes = false;
        public string ServerSeed; // this one here is always checked for being null
        public string Server = "";
        public string User = "";
        public string Password = "";
        public float UnsentRoomWeightMultiplier = 1f;
        public int totalRoachesReceived = 0;
        public int totalCreditsReceived = 0;

        public void EnableDeathlink()
        {
            if (ArchipelagoClient.Deathlinkservice == null)
            {
                CommandConsole.Log("No deathlink object present");
                return;
            }
            Deathlink = true;
            ArchipelagoClient.Deathlinkservice.EnableDeathLink();
        }

        public void DisableDeathlink()
        {
            Deathlink = false;
            ArchipelagoClient.Deathlinkservice.DisableDeathLink();
        }

        public void AddTotalRoaches(int amount, bool credits = false)
        {
            if (!credits)
            {
                APItems.TotalRoachesReceived += amount;
                if (APItems.TotalRoachesReceived <= totalRoachesReceived)
                    return;
                LoanAmount += amount;
                CL_GameManager.runRoaches += amount;
                totalRoachesReceived = APItems.TotalRoachesReceived;
            }
            else
            {
                APItems.TotalCreditsReceived += amount;
                if (APItems.TotalCreditsReceived <= totalCreditsReceived)
                    return;
                CL_GameManager.globalRoaches += amount;
                totalCreditsReceived = APItems.TotalCreditsReceived;
            }
        }

        public void SaveOptions()
        {
            File.WriteAllText(
                $"{Application.persistentDataPath}\\Archipelago\\ClientOptions.json",
                JsonUtility.ToJson(ClientOptions)
            );
            Logger.LogInfo($"Saving client options as {JsonUtility.ToJson(ClientOptions)}");
        }

        public void LoadOptions()
        {
            string jsonString = File.ReadAllText(
                $"{Application.persistentDataPath}\\Archipelago\\ClientOptions.json"
            );
            Logger.LogInfo($"Loading client options as: {jsonString}");
            ClientOptions = JsonUtility.FromJson<CLOptions>(jsonString) ?? new CLOptions();
        }

        // deprecated after implementation of autocomplete
        public static void ListClientSettings(string[] args)
        {
            CommandConsole.Log(
                $"Deathlink: {ClientOptions.Deathlink} \nDeathlink Amnesty: {ClientOptions.DeathlinkAmnesty}"
            );
        }
    }
}
