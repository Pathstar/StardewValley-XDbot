using System;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

// for ChatBox
using HarmonyLib;

namespace XDBot;


// namespace StardewModdingAPI.Events;

// //
// // Summary:
// //     Events raised when something changes in the world.
// public interface IWorldEvents
// {

public class ModEntry : Mod {
    public static ModEntry Instance { get; private set; }
    internal Config config;
    public override void Entry(IModHelper helper) {
        Instance = this;
        config = helper.ReadConfig<Config>();

        // helper.Events.Player.Warped += OnWarped;

        XDCommands.Instance.Init(config);        
        // helper.Events.Multiplayer.ModMessageReceived += OnModMessageReceived;
        // helper.ConsoleCommands.Add("eval", "执行一段 C# 表达式", EvalCommand);

        // 监听每天开始事件
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        Game1.chatBox.maxMessages = 1024;
        Chat.Init(helper, config);
        var harmony = new Harmony(ModManifest.UniqueID);
        harmony.PatchAll();
    }

    private void OnWarped(object sender, WarpedEventArgs e) {
        try {
            Monitor.Log($"玩家: {e.Player.Name}", LogLevel.Debug);
            Monitor.Log($"旧位置: {e.OldLocation.Name}", LogLevel.Debug);
            Monitor.Log($"新位置: {e.NewLocation.Name}", LogLevel.Debug);
            Monitor.Log($"是否本地玩家: {e.IsLocalPlayer}", LogLevel.Debug);
            if (e.NewLocation.Name == "Farm") {
                XDTools.TakeFarmPanorama(0.1f, "test111111");
            }
        }
        catch (Exception exception) {
            Monitor.Log("xd Failed to use e on OnWarped. " + exception);
        }
    }

    private void OnDayStarted(object sender, DayStartedEventArgs e) {
        XDTools.TakeFarmPanorama(0.1f, "test111111");
    }


}
