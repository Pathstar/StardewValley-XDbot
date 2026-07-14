using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using StardewValley;

namespace XDBot;

public sealed class CommandContext {
    public Farmer Player { get; init; }
    public string Input { get; init; }
    public string Command { get; set; } = string.Empty;
    public string Arg { get; set; } = string.Empty;
    public long Id { get; set; }
    public int ChatKind { get; set; } = 0;
    public LocalizedContentManager.LanguageCode Language { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public string ColorStr { get; set; } = string.Empty;
    public CommandContext() { }
    public CommandContext(string input) {
        Input = input;
    }
}

public static class CommandTool {
    // 处理器现在接受 CommandContext
    static readonly ConcurrentDictionary<string, Func<CommandContext, ValueTask>> _handlers = new();

    public static event Action<CommandContext> UnknownCommand;

    // 基本注册：直接提供 ValueTask 版本
    public static void Register(string name, Func<CommandContext, ValueTask> handler)
        => _handlers[name.ToLowerInvariant()] = handler;

    // 注册同步 Action<CommandContext>
    public static void Register(string name, Action<CommandContext> handler)
        => _handlers[name.ToLowerInvariant()] = ctx => { handler(ctx); return ValueTask.CompletedTask; };

    // 注册返回任意值的同步函数（忽略返回值）
    public static void Register<T>(string name, Func<CommandContext, T> handler)
        => _handlers[name.ToLowerInvariant()] = ctx => { _ = handler(ctx); return ValueTask.CompletedTask; };

    // 支持多个别名一次注册
    public static void Register(string[] names, Action<CommandContext> handler) {
        foreach (var n in names) _handlers[n.ToLowerInvariant()] = ctx => { handler(ctx); return ValueTask.CompletedTask; };
    }

    // 分发：构造 CommandContext 并传入处理器
    // public static ValueTask Dispatch(string input, Farmer farmer) {
    //     if (!string.IsNullOrWhiteSpace(input)) {
    //         var i = input.IndexOf(' ');
    //         var cmd = i < 0 ? input : input[..i];
    //         var arg = i < 0 ? string.Empty : input[(i + 1)..].TrimStart();

    //         if (_handlers.TryGetValue(cmd.ToLowerInvariant(), out var h)) {
    //             var ctx = new CommandContext {
    //                 Farmer = farmer,
    //                 Command = cmd,
    //                 Arg = arg,
    //                 Input = input
    //             };
    //             return h(ctx);
    //         }
    //     }

    //     UnknownCommand?.Invoke(input);
    //     return ValueTask.CompletedTask;
    // }
    public static ValueTask Dispatch(CommandContext ctx) {
        if (!string.IsNullOrWhiteSpace(ctx.Input)) {
            var i = ctx.Input.IndexOf(' ');
            ctx.Command = i < 0 ? ctx.Input : ctx.Input[..i];
            ctx.Arg = i < 0 ? string.Empty : ctx.Input[(i + 1)..].TrimStart();

            if (_handlers.TryGetValue(ctx.Command.ToLowerInvariant(), out var h)) {
                return h(ctx);
            }
        }

        UnknownCommand?.Invoke(ctx);
        return ValueTask.CompletedTask;
    }

}



