using System;
using StardewValley;
using StardewModdingAPI;

// Color
using Microsoft.Xna.Framework;
using Microsoft.CodeAnalysis.Scripting;

namespace XDBot;

public class XDTools {


    public static void EvalCommand(string[] args) {
        try {
            string code = string.Join(" ", args);
            var result = Microsoft.CodeAnalysis.CSharp.Scripting.CSharpScript
                .EvaluateAsync<object>(code).Result;

            Log($"结果: {result}", LogLevel.Info);
        }
        catch (Exception ex) {
            Log($"执行失败: {ex}", LogLevel.Error);
        }
    }
    public static void Log(string message, LogLevel level=LogLevel.Info)
    {
        if (!ModEntry.Instance.config.debugMode || level == LogLevel.Debug) {
            return;
        }
        ModEntry.Instance.Monitor.Log(message, level);
    }

    public static void TakeFarmPanorama(float? in_scale=0.25f, string screenshot_name="") {
        string screenshot_name2 = screenshot_name;

        if (string.IsNullOrWhiteSpace(screenshot_name)) {
            DateTime utcNow = DateTime.UtcNow;
            screenshot_name2 = $"{XDUtils.ToSafeFileNameStrict(Game1.GetSaveGameName())}_{Game1.year}-{Game1.season}-{Game1.dayOfMonth}-{Game1.timeOfDay}" + 
                $"_{utcNow.Month}-{utcNow.Day}-{utcNow.Year}_{(int)utcNow.TimeOfDay.TotalMilliseconds}";
        }
        // @xd exec Game1.game1.takeMapScreenshot(0.25f, 
    
        // "一二三四五六" +
        // "一二三四五六", () => {
        // });

        // @xd exec Game1.game1.takeMapScreenshot(0.25f, "");
        Game1.game1.takeMapScreenshot(in_scale, screenshot_name2, () =>
        {
            Log($"xd 截图完成", LogLevel.Debug);
        });

        // // public string takeMapScreenshot(float? in_scale, string screenshot_name, Action onDone)
        // // 学习资料：
        // // https://stardewvalleywiki.com/Modding:Modder_Guide/APIs
        // // https://stardewvalleywiki.com/Modding:Modder_Guide/Game_API
    }

    public static void LocalMessage(string message, Color color=default) {
        // Game1.chatBox.addInfoMessage(Game1.cwontent.LoadString("Strings\\UI:Chat_PlayerJoined", sub));

        if (color == default) {
            color = new Color(255, 255, 255);
        }
        Game1.chatBox.addMessage(message, color);
        Chat.chatSaver.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [XDbot] {message}");
        // or receiveChatMessage
    }

    public static void BotMessage(string message, Color color=default) {
        // Game1.chatBox.addInfoMessage(Game1.content.LoadString("Strings\\UI:Chat_PlayerJoined", sub));
        LocalMessage("[XDbot] " + message, color);
        // or receiveChatMessage
    }

    public static void Say(string message) {
        // Game1.server.sendMessage
        // 模组间通信
        // Helper.Multiplayer.SendMessage();OutgoingMessage msg = new OutgoingMessage(2, player, 0, 1, "大家好，这是测试消息！");

        // Game1.server.sendMessage(Game1.player.UniqueMultiplayerID, 
        // new StardewValley.Network.OutgoingMessage(2, Game1.player, "aaaaaaaaaa"));
        
        // Game1.server.sendMessage(Game1.player.UniqueMultiplayerID, 26, Game1.player, "aaaaaa");
        // Game1.chatBox.textBoxEnter(message);

        Game1.Multiplayer.sendChatMessage(LocalizedContentManager.CurrentLanguageCode, message, Multiplayer.AllPlayers);
        // Game1.chatBox.receiveChatMessage(Game1.player.UniqueMultiplayerID, 0, LocalizedContentManager.CurrentLanguageCode, message);
        BotMessage(message);
        // Game1.otherFarmers.Keys
    }


    public static void Exec(string command, ScriptOptions options, object globals) {
        try {
            var execResult = Microsoft.CodeAnalysis.CSharp.Scripting.CSharpScript.EvaluateAsync<object>(
                command,
                options,
                globals
            ).Result;
            // dynamic globals = new System.Dynamic.ExpandoObject();
            // globals.player = player;
            // globals.Instance = Instance;
            // globals.game1 = Game1.game1;
            // globals.msgResult = msgResult;
            // globals.cmdResult = cmdResult;
            // globals.color = color;
            Log($"结果: {execResult}", LogLevel.Info);
            // Game1.chatBox.cheat
        }
        catch (Exception ex) {
            Log($"执行失败: {ex}", LogLevel.Error);
        }
    }


}
