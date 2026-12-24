using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Color = UnityEngine.Color;
using Logger = UnityEngine.Logger;

namespace WKRando;

public partial class Plugin
{
    [HarmonyPatch(typeof(CommandConsole), "Awake")]
    class AddCommands
    {
        private static void ChangeLoanCommand(string[] args)
        {
            if (args.Length == 0 || args[0] == "")
            {
                CommandConsole.Log("Incorrect format: Uses a single integer");
            }
            else
            {
                LoanAmount = int.Parse(args[0]);
            }
        }

        public static void CheatRoachesInCommand(string[] args)
        {
            try
            {
                CL_GameManager.runRoaches = int.Parse(args[0]);
            }
            catch
            {
                CommandConsole.Log("Requires a single integer");
            }
        }

        private static async void TryConnectCommand(string[] args)
        {
            if (args.Length == 0)
            {
                await ArchipelagoClient.Connect();
            }
            else if (args.Length == 1)
            {
                await ArchipelagoClient.Connect(args[0]);
            }
            else if (args.Length == 2)
            {
                await ArchipelagoClient.Connect(args[0], args[1]);
            }
            else
            {
                await ArchipelagoClient.Connect(args[0], args[1], args[2]);
            }
        }

        private static void SetPasswordCommand(string[] args)
        {
            if (args.Length == 0)
            {
                ClientOptions.Password = "";
            }
            else
            {
                ClientOptions.Password = string.Join(" ", args);
            }
        }

        private static void ResetAPSaveData(string[] args)
        {
            //Creates a fresh save
            CommandConsole.Log("Resetting Save...");
            File.Create(
                Path.Combine(
                    Application.persistentDataPath,
                    $"{ClientOptions.ServerSeed ?? "rando"}_save.json"
                )
            );
        }

        private static async void DisconnectCommand(string[] args)
        {
            await ArchipelagoClient.Disconnect(false);
        }

        private static void SetDebuffs(string[] args)
        {
            if (args.Length < 1 || !int.TryParse(args[0], out int result))
            {
                CommandConsole.Log("Requires a single integer");
                return;
            }

            APItems.TargetAPDebuffCount = result;
        }

        private static void TestPopup(string[] args)
        {
            string text = "Test message";
            if (args.Length > 0)
            {
                text = args.Join();
            }

            CL_ProgressionManager.ShowUnlockPopup(
                APItems.SpriteFromPath("WKRando/Assets/Archipelago_Icon.png"),
                "Test Popup",
                text,
                new Color(0f, 1f, 0f)
            );
        }

        private static void ChangeClientSettings(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                try
                {
                    switch (args[i].ToLower().Replace('-', '_')) //hehe, lil faces
                    {
                        case "deathlink":
                            Logger.LogInfo($"deathlink...");
                            if (args[i + 1] == "amnesty")
                            {
                                ClientOptions.DeathlinkAmnesty = Convert.ToInt32(args[i + 2]);
                                Logger.LogInfo($"setting deathlink amnesty to {args[i + 2]}");
                                CommandConsole.Log($"setting deathlink amnesty to {args[i + 2]}");
                            }
                            else
                            {
                                if (Convert.ToBoolean(args[i + 1]))
                                {
                                    ClientOptions.EnableDeathlink();
                                }
                                else if (!Convert.ToBoolean(args[i + 1]))
                                {
                                    ClientOptions.DisableDeathlink();
                                }

                                Logger.LogInfo($"Setting Deathlink to {args[i + 1]}");
                                CommandConsole.Log($"Setting Deathlink to {args[i + 1]}");
                            }

                            break;

                        case "deathlink_amnesty":
                            ClientOptions.DeathlinkAmnesty = Convert.ToInt32(args[i + 1]);
                            Logger.LogInfo($"Setting Deathlink-amnesty to {args[i + 1]}");
                            CommandConsole.Log($"Setting Deathlink-amnesty to {args[i + 1]}");
                            break;

                        case "free_disk_vendors":
                            ClientOptions.FreeDiskVendors = Convert.ToBoolean(args[i + 1]);
                            Logger.LogInfo($"Setting Free-disk-vendors to {args[i + 1]}");
                            CommandConsole.Log($"Setting Free-disk-vendors to {args[i + 1]}");
                            break;

                        case "unlock_all_endless":
                            ClientOptions.UnlockAllEndlessModes = Convert.ToBoolean(args[i + 1]);
                            Logger.LogInfo($"Setting Unlock-all-endless to {args[i + 1]}");
                            CommandConsole.Log($"Setting Unlock-all-endless to {args[i + 1]}");
                            break;

                        case "unlock_all_challenge":
                            APOptions.ChallengesEnabled = Convert.ToBoolean(args[i + 1]);
                            Logger.LogInfo($"Setting Unlock-all-challenge to {args[i + 1]}");
                            CommandConsole.Log($"Setting Unlock-all-challenge to {args[i + 1]}");
                            break;

                        case "set_unsent_room_weights":
                            ClientOptions.UnsentRoomWeightMultiplier = float.Parse(args[i + 1]);
                            Logger.LogInfo($"Setting Unseen-room-weights to {args[i + 1]}");
                            CommandConsole.Log($"Setting Unseen-room-weights to {args[i + 1]}");
                            break;
                    }
                }
                catch
                {
                    CommandConsole.Log("Invalid command arguments");
                }
            }

            ClientOptions.SaveOptions();
        }

        private static void TestArchipelagoDeath(string[] args)
        {
            if (args.Length >= 1)
            {
                ArchipelagoClient.DeathMessage = string.Join(" ", args);
            }

            ENT_Player.playerObject.Kill("deathlink");
        }

        private static void SetProgressionUnlockFlag(string[] args)
        {
            try
            {
                APItems.ProgressionUnlocks[args[0]] = Convert.ToBoolean(args[1]);
                CommandConsole.Log($"Set {args[0]} to {args[1]} successfully.");
            }
            catch
            {
                CommandConsole.Log("Invalid command arguments");
            }
        }

        private static void SetPopupSizeCommand(string[] args)
        {
            if (args.Length >= 1 && float.TryParse(args[0], out float size))
            {
                PopupSizeFactor = size;
                while (false && CL_ProgressionManager.instance.popupAsset.showingAnimation)
                {
                    CommandConsole.Log("Currently showing a popup!");
                    return;
                }

                CL_ProgressionManager.instance.popupAsset.Awake();
                CommandConsole.Log($"Set size to {args[0]} successfully.");
            }
            else
            {
                CommandConsole.Log("Invalid command arguments");
            }
        }

        static void Postfix()
        {
            CommandConsole
                .BuildCommand("setdebuff", SetDebuffs)
                .NotCheat()
                .Description(
                    "Sets the number of archipelago debuffs to the specified integer. Using a negative integer will apply buffs instead."
                );
            CommandConsole
                .BuildCommand("setloan", ChangeLoanCommand)
                .Description("Sets the starting roach loan value to the specified value");
            CommandConsole
                .BuildCommand("connect", TryConnectCommand)
                .NotCheat()
                .Description("Attempts to connect to Archipelago Server \n")
                .OverValue(() =>
                    (object)
                        $"\n    <color=yellow>Servername:</color> {(ClientOptions.Server.IsNullOrWhiteSpace() ? "none" : ClientOptions.Server)} "
                    + $"\n    <color=yellow>Username:</color> {(ClientOptions.User.IsNullOrWhiteSpace() ? "none" : ClientOptions.User)} "
                    + $"\n    <color=yellow>Password:</color> {(ClientOptions.Password.IsNullOrWhiteSpace() ? "none" : new string('*', ClientOptions.Password.Length))}"
                );
            CommandConsole
                .BuildCommand("resetapsave", ResetAPSaveData)
                .Description("Deprecated command");
            CommandConsole
                .BuildCommand("say", ArchipelagoClient.Say)
                .NotCheat()
                .Description("Sends a message to the archipelago client.");
            CommandConsole
                .BuildCommand("disconnect", DisconnectCommand)
                .NotCheat()
                .Description("Disconnects from the Archipelago Server");
            CommandConsole.BuildCommand("testpopup", TestPopup).NotCheat();
            CommandConsole
                .BuildCommand("ResetClientOptions", ArchipelagoClient.SetClientOptions)
                .NotCheat()
                .Description("Resets your client options back to what is listed in the yaml");
            //Deprecated CommandConsole.BuildCommand("ListClientOptions", CLoptions.ListClientSettings).NotCheat().Description("Lists all options in the client settings, that can be set by the player in the client");
            CommandConsole
                .BuildCommand("ChangeClientOptions", ChangeClientSettings)
                .NotCheat()
                .Description(
                    "Changes options, use ListOptions to get a list of the ones you can change, spaces and both dashes work"
                )
                .AutocompleteCustom(autocomplete =>
                {
                    if (autocomplete.activeArg < 0 || autocomplete.activeArg > 1)
                    {
                        autocomplete.Reject();
                    }
                    else if (autocomplete.activeArg == 0)
                    {
                        autocomplete.FromArrayWithDesc(
                            new List<(string name, string desc)>
                            {
                                (
                                    "deathlink",
                                    $"Sets deathlink with true or false: {ClientOptions.Deathlink}"
                                ),
                                (
                                    "deathlink-amnesty",
                                    $"Sets receive amnesty with integer: {ClientOptions.DeathlinkAmnesty}"
                                ),
                                (
                                    "free-disk-vendors",
                                    $"Sets whether or not disk vendors are free: {ClientOptions.FreeDiskVendors}"
                                ),
                                (
                                    "unlock-all-endless",
                                    $"Unlocks all endless modes: {ClientOptions.UnlockAllEndlessModes}"
                                ),
                                (
                                    "unlock-all-challenge",
                                    $"Unlocks all challenge modes: {APOptions.ChallengesEnabled}"
                                ),
                                (
                                    "set-unsent-room-weights",
                                    $"Sets the spawn chance multiplier for unsent rooms (uses decimal): {ClientOptions.UnsentRoomWeightMultiplier}"
                                ),
                            }
                        );
                    }
                    else if (autocomplete.activeArg == 1)
                    {
                        string n = autocomplete.args[0];
                        if (
                            n == "deathlink"
                            || n == "free-disk-vendors"
                            || n == "unlock-all-endless"
                            || n == "unlock-all-challenge"
                        )
                        {
                            autocomplete.FromArray(["true", "false"]);
                        }
                    }
                });
            CommandConsole
                .BuildCommand("setpassword", SetPasswordCommand)
                .NotCheat()
                .Description("Sets the password -- no argument sets password to none");
            CommandConsole
                .BuildCommand("TestArchipelagoDeath", TestArchipelagoDeath)
                .Description("Kills the player with the specified death message");
            CommandConsole
                .BuildCommand("SetUnlockFlag", SetProgressionUnlockFlag)
                .Description("Debug")
                .AutocompleteCustom(autocomplete =>
                {
                    if (autocomplete.activeArg < 0 || autocomplete.activeArg > 1)
                    {
                        autocomplete.Reject();
                    }
                    else if (autocomplete.activeArg == 0)
                    {
                        autocomplete.FromArray(APItems.ProgressionUnlocks.Keys.ToList());
                    }
                    else if (autocomplete.activeArg == 0)
                    {
                        autocomplete.FromArray([
                            APItems.ProgressionUnlocks[autocomplete.ArgumentAt(1)].ToString(),
                            (!APItems.ProgressionUnlocks[autocomplete.ArgumentAt(1)]).ToString(),
                        ]);
                    }
                });
            CommandConsole
                .BuildCommand("SetPopupSizeFactor", SetPopupSizeCommand)
                .Description(
                    "Sets the size factor of the various popups. Minimum of 0.5, maximum of 3"
                );

            Logger.LogInfo("Successfully Injected Commands");
        }
    }

    [HarmonyPatch(typeof(CL_GameManager), "LoadIn", MethodType.Enumerator)]
    class PatchCommands
    {
        static void Postfix()
        {
            Loaded = true;
        }

        //Alters the roach loan value to refer to the LoanAmount value instantiated in this Plugin.cs file
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchForward(false, new CodeMatch(OpCodes.Ldc_I4_S))
                .SetInstructionAndAdvance(
                    new CodeInstruction(
                        OpCodes.Ldsfld,
                        AccessTools.Field(typeof(Plugin), nameof(LoanAmount))
                    )
                )
                .InstructionEnumeration();
        }
    }
}
