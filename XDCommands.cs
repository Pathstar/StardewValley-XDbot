using System;
using StardewValley;
using StardewModdingAPI;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
namespace XDBot;

// // 1. 同步方法组（最简）
// CommandTool.Register("echo", Console.WriteLine);
// await CommandTool.DispatchAsync("echo hello world");

// // 2. 同步 lambda
// CommandTool.Register("upper", s => Console.WriteLine(s.ToUpper()));
// await CommandTool.DispatchAsync("upper hello");

// // 3. 异步 Task 方法（直接传，不用 async/await）
// CommandTool.Register("save", async s => await System.IO.File.WriteAllTextAsync("log.txt", s));
// await CommandTool.DispatchAsync("save some data");

// // 4. 异步方法返回 Task 的命名方法
// async Task MyAsyncHandler(string s) => await Task.Delay(10);
// CommandTool.Register("delay", MyAsyncHandler);
// await CommandTool.DispatchAsync("delay ok");

// // 5. 同步函数返回值（返回值会被忽略）
// CommandTool.Register<int>("len", s => s.Length);
// await CommandTool.DispatchAsync("len hello");

// // 6. 多别名一次注册
// CommandTool.Register(new[] { "quit", "exit" }, s => Environment.Exit(0));
// await CommandTool.DispatchAsync("quit now");

public class XDCommands
{
    public static XDCommands Instance { get; } = new XDCommands();

    internal Config config;
    private TcpClientBot client;
    private bool initialized = false;
    private XDCommands() { }
    public void Init(Config _config)
    {
        if (initialized) return;
        initialized = true;

        config = _config;

        client = config.isLocal
            ? new TcpClientBot("127.0.0.1", config.port, config.clientName)
            : new TcpClientBot(config.ip, config.port, config.clientName);

        CommandTool.Register("takefarmshot", ctx => {
            string args = ctx.Arg;
            var (node, rest) = XDUtils.GetNextNode(args);
            int in_scale_percent = 0;
            try {
                in_scale_percent = int.Parse(node);
            } catch {
                XDTools.Log($"[Command] 非整数 takefarmshot arg: {args}");
                return;
            }
            float in_scale = in_scale_percent / 100f;
            XDTools.TakeFarmPanorama(in_scale);
        });

        CommandTool.Register("printmessage", ctx => {
            // XDTools.Log($"{string.Join("\n", Game1.chatBox.messages)}", LogLevel.Debug);
            // string logText = string.Join(
            //     "\n",
            //     Game1.chatBox.messages.Select(
            //         chatMsg => string.Join(
            //             "", 
            //             chatMsg.message.Select(snippet => snippet.message)
            //         )
            //     )
            // );

            // string logText = "消息: ";
            // foreach (var chatMsg in Game1.chatBox.messages) {
            //     string msgText = "";
            //     foreach (var snippet in chatMsg.message) {
            //         msgText += snippet.message + "-";
            //     }
            //     logText += msgText + "\n";
            // }

            // XDTools.Log(logText);

            string logText = "消息: ";
            foreach (var chatMsg in Game1.chatBox.messages) {
                logText += chatMsg.message[0].message + "\n";
            }

            XDTools.Log(logText);
        });

        CommandTool.Register("pt", SendPtCommands);
        CommandTool.Register("debug", ctx => {
            if (ctx.Arg == "on") {
                config.debugMode = true;
                XDTools.Log($"[Command] debug mode ON", LogLevel.Info);
            } else if (ctx.Arg == "off") {
                config.debugMode = false;
                XDTools.Log($"[Command] debug mode OFF", LogLevel.Info);
            } else {
                XDTools.Log($"[Command] debug mode: {config.debugMode}", LogLevel.Info);
            }
            
        });


        CommandTool.UnknownCommand += SendXDCommands;

        client.MessageReceived += msg =>
        {
            XDTools.Log($"Received line: {msg}");
            JsonElement root = XDUtils.ParseRootElement(msg);
            object rawMessage = XDUtils.DictGet(root, "message", "");
            string message;
            if (rawMessage is List<string> list){
                message = string.Join("", list);
            }
            else {
                message = rawMessage?.ToString() ?? "";
            }
            XDTools.Say(message);
        };
    }
    

    private void SendPtCommands(CommandContext ctx) {
        client.SendJson( new {
            message = ctx.Prefix,
            command = ctx.Arg,
            name = ctx.Player.Name,
            target = "pt"
        });
    }

    private void SendXDCommands(CommandContext ctx) {
        client.SendJson(new {
            message = ctx.Prefix,
            command = ctx.Input,
            name = ctx.Player.Name
        });
    }
}

// public class XDCommands {

//     private readonly bool isLocal = true;
//     private TcpClientBot client;

//     public void Init() {
//         client = isLocal ? new TcpClientBot("127.0.0.1", 9000) : new TcpClientBot("127.0.0.1", 9000);

//         // await client.SendAsync("Hello Python");
//         // # stream.Write(Encoding.UTF8.GetBytes("ID: CSHARP\n"));
//         // CommandTool.Register("echo", Console.WriteLine);
//         // CommandTool.Register("len", s => s.Length);
//         // CommandTool.Register("save", async s => await System.IO.File.WriteAllTextAsync("log.txt", s));
//         // CommandTool.Register(new[] { "quit", "exit" }, s => Environment.Exit(0));
//         // await CommandTool.DispatchAsync("save some data");
//         CommandTool.Register("takefarmshot", s => {
//             // todo get next node
//         });

//         CommandTool.Register("pt", SendPtCommands);

//         CommandTool.UnknownCommand += SendXDCommands;
        
//         client.MessageReceived += msg =>
//         {
//             XDTools.Say(msg);
//         };

//     }

//     // async private void SendXDCommands(string s)
//     // {
//     //     var payload = new Dictionary<string, string>
//     //     {
//     //         ["message"] = s,
//     //         ["target"] = "pt"
//     //     };

//     //     string json = System.Text.Json.JsonSerializer.Serialize(payload);
//     //     await client.Send(json);
//     // }
//     private void SendPtCommands(string s) {
//         client.Send(JsonSerializer.Serialize(new { 
//             message = s, 
//             target = "pt" 
//         }));
//     }

//     private void SendXDCommands(string s) {
//         client.Send(JsonSerializer.Serialize(new { 
//             message = s
//         }));
//     }

// }















/*
    Game1.game1.takeMapScreenshot(Game1._locationLookup["Farm"], 0.25f, "test114514", () => {
        XDTools.Log($"xd 截图完成", LogLevel.Debug);
    });



    var method = typeof(Game1).GetMethod(
        "takeMapScreenshot",
        System.Reflection.BindingFlags.NonPublic | 
        System.Reflection.BindingFlags.Instance
    );

    method.Invoke(
        Game1.game1,
        new object[] {
            Game1._locationLookup["BusStop"],
            0.25f,
            "test114514",
            () => {
                
            }
        }
    );
*/


