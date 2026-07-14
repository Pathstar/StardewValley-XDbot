using System;
using StardewModdingAPI;
using StardewValley;

// for ChatBox
using HarmonyLib;
using StardewValley.Menus;
using Microsoft.CodeAnalysis.Scripting;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
namespace XDBot;
// FarmPanorama.ModEntry.Instance.TakeFarmPanorama(0.2f, "test2");
// XDTools.Log($"{cmdResult.command}", StardewModdingAPI.LogLevel.Debug);

// typeof(StardewValley.Menus.ChatBox).GetField("cheatHistory",
// System.Reflection.BindingFlags.NonPublic | 
// System.Reflection.BindingFlags.Instance).GetValue(Game1.chatBox); 


// typeof(StardewValley.Menus.ChatBox).GetField("maxMessages",
// System.Reflection.BindingFlags.NonPublic | 
// System.Reflection.BindingFlags.Instance).GetValue(Game1.chatBox); 

// typeof(StardewValley.Menus.ChatBox).GetField("maxMessages",
// System.Reflection.BindingFlags.Public | 
// System.Reflection.BindingFlags.Instance).GetValue(Game1.chatBox).ToString(); 


// var fields = type
// .GetFields(
//     BindingFlags.Public |
//     BindingFlags.NonPublic |
//     BindingFlags.Instance |
//     BindingFlags.Static |
//     BindingFlags.FlattenHierarchy
// );

// // 所有属性
// var props = type
// .GetProperties(
//     BindingFlags.Public |
//     BindingFlags.NonPublic |
//     BindingFlags.Instance |
//     BindingFlags.Static
// );

// // 所有方法
// var methods = type
// .GetMethods(
//     BindingFlags.Public |
//     BindingFlags.NonPublic |
//     BindingFlags.Instance |
//     BindingFlags.Static
// );


// cant use
// foreach (var f in typeof(StardewValley.Menus.ChatBox)
//     .GetFields(System.Reflection.BindingFlags.Public |
//                System.Reflection.BindingFlags.NonPublic |
//                System.Reflection.BindingFlags.Instance))
// {
//     string jsonDict = JsonSerializer.Serialize(
//         f.GetValue(Game1.chatBox));
//     System.Console.WriteLine($"{f.Name}: {jsonDict}");
// }

// foreach (var f in typeof(StardewValley.Menus.ChatBox)
//     .GetFields(System.Reflection.BindingFlags.Public |
//                System.Reflection.BindingFlags.NonPublic |
//                System.Reflection.BindingFlags.Instance))
// {
//     object value = f.GetValue(Game1.chatBox);
//     try
//     {
//         string json = JsonSerializer.Serialize(value);
//         System.Console.WriteLine($"{f.Name}: {json}");
//     }
//     catch
//     {
//         System.Console.WriteLine($"{f.Name}: <不可序列化类型 {value?.GetType().Name}>");
//     }
// }

// Game1.chatBox.cheat("test")


// Game1.Multiplayer.sendChatMessage(
//     LocalizedContentManager.CurrentLanguageCode, 
//     "aaa", 
//     StardewValley.Multiplayer.AllPlayers);
// cant

public class Chat {
    internal static Config config;
    private static IModHelper Helper;
    private static ITranslationHelper I18n;
    public static List<string> chatMessages;
    public static string commandTrigge = config.commandTrigge;

    public static XDUtils.BatchBuffer<string> chatSaver = new(
        batchFunc: SaveMessagesToFile,
        saveIntervalSeconds: 10
    );

    public static void Init(IModHelper helper, Config _config) {
        config = _config;
        Helper = helper;
        I18n = helper.Translation;
        GameRunner.instance.Exiting += OnGameExiting;    
    }

    private static void OnGameExiting(object sender, EventArgs e){
        Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [OnGameExiting] 退出游戏...");
        chatSaver.Add($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 退出游戏...");
        chatSaver.Flush();
        Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [OnGameExiting] 完成操作");
    }

    public class Globals {
        public Farmer player { get; set; }
        public Game1 game1 { get; set; }
        public ModEntry Instance { get; set; }
        public (string message, string color) msgResult { get; set; }
        public (string command, string prefix) cmdResult { get; set; }
        public string colorStr { get; set; }
    }

    [HarmonyPatch(typeof(ChatBox), nameof(ChatBox.receiveChatMessage))]
    public class ChatBoxPatch {
        public static void Postfix(long sourceFarmer, int chatKind, LocalizedContentManager.LanguageCode language, string message) {
            Task.Run(async () => {
                XDTools.Log($"message: {message}", LogLevel.Debug);
                var msgResult = XDUtils.ExtractEndColor(message);
                string msg = msgResult.message;
                string colorStr = msgResult.color;
                XDTools.Log($"msgResult: {msg}|{colorStr}", LogLevel.Debug);
                Farmer player = null;
                // StardewValley.Menus.ChatBox.
                // Instance.Helper.Multiplayer.SendMessage();
                
                try {
                    player = Game1.GetPlayer(sourceFarmer);
                } catch (Exception){
                    XDTools.Log($"↑ Not a player", LogLevel.Debug);
                }                   
                if (player == null) {
                    return;
                }

                string playerName = player.Name;
                chatSaver.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{playerName}] {msg}");

                try {
                    XDTools.Log($"Game1.GetPlayer: {player.Name}", LogLevel.Debug);
                    string onlinePlayerName = Game1.Multiplayer.getUserName(sourceFarmer);
                    XDTools.Log($"Game1.Multiplayer.getUserName: {onlinePlayerName}", LogLevel.Debug);
                } catch (Exception) {}

                // Command
                var cmdResult = XDUtils.ExtractCommand(msg, commandTrigge);
                if ( cmdResult.command == null) {
                    return;
                }



                string command = cmdResult.command.TrimStart();

                var (node, rest) = XDUtils.GetNextNode(command);
                if (node == "exec") {
                    ScriptOptions options = ScriptOptions.Default
                    .AddReferences(
                        typeof(Game1).Assembly,
                        typeof(ModEntry).Assembly,
                        typeof(XDUtils).Assembly,
                        typeof(XDTools).Assembly,
                        typeof(Chat).Assembly,
                        typeof(JsonSerializer).Assembly
                    )
                    .AddImports(
                        "StardewValley",
                        "StardewValley.Game1",
                        "StardewModdingAPI",
                        "System.Text.Json",
                        "System.Reflection",
                        "XDBot"
                    );

                    var globals = new Globals {
                        player = player,
                        game1 = Game1.game1,
                        msgResult = msgResult,
                        cmdResult = cmdResult,
                        colorStr = colorStr,
                        Instance = ModEntry.Instance
                    };

                    XDTools.Exec(rest, options, globals);
                    return;
                }
                // var ctx = new CommandContext {
                //     Player = player,
                //     RawInput = command
                // };

                var ctx = new CommandContext(command){
                    Player = player,
                    Id = sourceFarmer,
                    ChatKind = chatKind,
                    Language = language,
                    PlayerName = playerName,
                    Message = msg,
                    Prefix = cmdResult.prefix,
                    ColorStr = colorStr
                };

                await CommandTool.Dispatch(ctx);
            });
        }
    }

    
    /// <summary>
    /// 保存回调：把 batch 追加写入 chat_history/chat_{yyyy-MM-dd}.txt
    /// </summary>
    private static void SaveMessagesToFile(List<string> batch)
    {
        if (batch == null || batch.Count == 0) return;

        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "chat_history");
        Directory.CreateDirectory(dir);

        string fileName = $"chat_{DateTime.Now:yyyy-MM-dd}.txt";
        string filePath = Path.Combine(dir, fileName);

        // 将每条消息按行追加到文件
        // 使用 File.AppendAllLines 保证原子性较好；也可以使用 File.AppendText/StreamWriter
        try
        {
            File.AppendAllLines(filePath, batch);
            Console.WriteLine($"Saved {batch.Count} messages to {filePath}");
        }
        catch (Exception ex)
        {
            // 抛出异常会被 BatchBuffer 捕获并回退数据
            Console.Error.WriteLine($"SaveBatchToDailyFile failed: {ex}");
            throw;
        }
    }
}

