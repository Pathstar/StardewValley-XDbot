using System;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
// for ChatBox
using HarmonyLib;

namespace XDBot;


using StardewValley.TerrainFeatures;
using Microsoft.Xna.Framework;

public class ModEntry : Mod {
    public static ModEntry Instance { get; private set; }
    internal Config config;

    public LargeTerrainFeatureListChangedEventArgs lastLFeature = null;
    public TerrainFeatureListChangedEventArgs lastFeature = null;

    public override void Entry(IModHelper helper) {
        Instance = this;
        config = helper.ReadConfig<Config>();

        helper.Events.Player.Warped += OnWarped;

        XDCommands.Instance.Init(config);        
        // helper.Events.Multiplayer.ModMessageReceived += OnModMessageReceived;
        // helper.ConsoleCommands.Add("eval", "执行一段 C# 表达式", EvalCommand);

        // 监听每天开始事件
        // helper.Events.GameLoop.DayStarted += OnDayStarted;
        
        // 监听大型地形特征变化
        helper.Events.World.LargeTerrainFeatureListChanged += OnLargeTerrainFeatureListChanged;
        // 监听普通地形特征变化
        helper.Events.World.TerrainFeatureListChanged += OnTerrainFeatureListChanged;
        helper.Events.World.ObjectListChanged += OnObjectListChanged;



        Chat.Init(helper, config);
        var harmony = new Harmony(ModManifest.UniqueID);
        harmony.PatchAll();
    }

    private void OnObjectListChanged(object sender, ObjectListChangedEventArgs e)
    {
        XDTools.Log($"[ObjectListChanged] Location: {e.Location.Name}, IsCurrentLocation: {e.IsCurrentLocation}", LogLevel.Debug);
        foreach (var feature in e.Added){
            XDTools.Log($"  Added Object: {feature.GetType().Name}", LogLevel.Debug);
        }
        foreach (var feature in e.Removed){
            XDTools.Log($"  Removed Object: {feature.GetType().Name}", LogLevel.Debug);
        }
    }


        /// <summary>
    /// 打印 LargeTerrainFeatureListChanged 的信息
    /// </summary>
    private void OnLargeTerrainFeatureListChanged(object sender, LargeTerrainFeatureListChangedEventArgs e)
    {
        lastLFeature = e;
        XDTools.Log($"[LargeTerrainFeatureListChanged] Location: {e.Location.Name}, IsCurrentLocation: {e.IsCurrentLocation}", LogLevel.Debug);

        // 打印新增的特征
        foreach (var feature in e.Added)
        {
            XDTools.Log($"  Added LargeTerrainFeature: {feature.GetType().Name}", LogLevel.Debug);
        }

        // 打印移除的特征
        foreach (var feature in e.Removed)
        {
            XDTools.Log($"  Removed LargeTerrainFeature: {feature.GetType().Name}", LogLevel.Debug);
        }
    }

    /// <summary>
    /// 打印 TerrainFeatureListChanged 的信息
    /// </summary>
    private void OnTerrainFeatureListChanged(object sender, TerrainFeatureListChangedEventArgs e)
    {
        lastFeature = e;
        XDTools.Log($"[TerrainFeatureListChanged] Location: {e.Location.Name}, IsCurrentLocation: {e.IsCurrentLocation}", LogLevel.Debug);

        // 打印新增的特征
        foreach (var kvp in e.Added)
        {
            Vector2 pos = kvp.Key;
            TerrainFeature feature = kvp.Value;
            XDTools.Log($"  Added TerrainFeature at ({pos.X},{pos.Y}): {feature.GetType().Name}", LogLevel.Debug);
        }

        // 打印移除的特征
        foreach (var kvp in e.Removed)
        {
            Vector2 pos = kvp.Key;
            TerrainFeature feature = kvp.Value;
            XDTools.Log($"  Removed TerrainFeature at ({pos.X},{pos.Y}): {feature.GetType().Name}", LogLevel.Debug);
        }
    }

    private void OnWarped(object sender, WarpedEventArgs e) {
        try {
            XDTools.Log($"玩家: {e.Player.Name}", LogLevel.Debug);
            XDTools.Log($"旧位置: {e.OldLocation.Name}", LogLevel.Debug);
            XDTools.Log($"新位置: {e.NewLocation.Name}", LogLevel.Debug);
            XDTools.Log($"是否本地玩家: {e.IsLocalPlayer}", LogLevel.Debug);
            // if (e.NewLocation.Name == "Farm") {
            //     XDTools.TakeFarmPanorama(0.1f, "test111111");
            // }
        }
        catch (Exception exception) {
            XDTools.Log("xd Failed to use e on OnWarped. " + exception);
        }
    }

    private void OnDayStarted(object sender, DayStartedEventArgs e) {
        // XDTools.TakeFarmPanorama(0.1f, "test111111");
    }


    // [HarmonyPatch(typeof(ChatMessage))]
    // [HarmonyPatch(MethodType.Constructor)]
    // public static class ChatMessagePatch
    // {
    //     public static void Postfix(ChatMessage __instance)
    //     {
    //         // 在初始化时自动添加一个 ChatSnippet
    //         XDTools.Log($"__instance.language {__instance.language} | LocalizedContentManager.CurrentLanguageCode: {LocalizedContentManager.CurrentLanguageCode}");
    //         __instance.message.Add(new ChatSnippet($"{DateTime.Now:HH:mm:ss} ", LocalizedContentManager.CurrentLanguageCode));
    //     }
    // }




    [HarmonyPatch(typeof(ChatBox))]
    [HarmonyPatch(MethodType.Constructor)]
    public static class ChatBoxCtorPatch
    {
        public static void Postfix(ChatBox __instance) {
            __instance.maxMessages = 1024;
        }
    }

}
