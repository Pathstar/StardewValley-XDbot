using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Text.Json;

namespace XDBot;

public class TcpClientBot : IDisposable
{
    public const string DefaultClientName = "STARDEW";
    private readonly string host;
    private readonly int port;
    private readonly string clientName;
    private TcpClient client;
    private NetworkStream stream;

    private readonly CancellationTokenSource cts = new();
    private readonly ConcurrentQueue<string> sendQueue = new();

    private bool initialized = false;
    private readonly object initLock = new();

    public event Action<string> MessageReceived;
    private static DateTime lastErrorLogTime = DateTime.MinValue;

    public TcpClientBot(string host, int port, string clientName=DefaultClientName)
    {
        string ClientName = string.IsNullOrWhiteSpace(clientName) ? DefaultClientName : clientName;
        this.host = host;
        this.port = port;
        this.clientName = ClientName;
    }

    // -----------------------------
    // Lazy Connect
    // -----------------------------
    public void ConnectOrInitialize()
    {
        if (initialized) return;

        lock (initLock)
        {
            if (initialized) return;

            StartConnectionManager();
            StartSendLoop();
            StartReceiveLoop();

            initialized = true;
        }
    }

    // -----------------------------
    // 发送接口（完全线程安全且非阻塞）
    // -----------------------------
    public void Send(string msg)
    {
        ConnectOrInitialize();
        sendQueue.Enqueue(AddNewLine(msg));
    }

    public void SendJson(object jsonObj)
    {
        var options = new JsonSerializerOptions{
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        string json = JsonSerializer.Serialize(jsonObj, options);
        Send(json);
    }

    // -----------------------------
    // 自动重连任务
    // -----------------------------
    private void StartConnectionManager()
    {
        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                if (client == null || !client.Connected)
                {
                    await PerformConnect();
                }
                await Task.Delay(2000, cts.Token);
            }
        });
    }

    private async Task PerformConnect()
    {
        try { client?.Close(); } catch { }

        client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port);
            stream = client.GetStream();

            // var id = AddNewLine("{\"client\":\"STARDEW\"}");
            var id = AddNewLine($"{{\"client\":\"{clientName}\"}}");
            var bytes = Encoding.UTF8.GetBytes(id);
            await stream.WriteAsync(bytes, cts.Token);
            
            Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [TcpClientBot] 成功连接并发送身份验证");
        }
        catch (Exception ex)
        {
            if ((DateTime.Now - lastErrorLogTime).TotalMinutes >= 1) {
                lastErrorLogTime = DateTime.Now;
                // Console.ForegroundColor = ConsoleColor.Gray;
                Console.WriteLine($"[{lastErrorLogTime:yyyy-MM-dd HH:mm:ss}] [TcpClientBot] 连接失败: {ex.Message}");
                // Console.ResetColor();
            }

            stream = null;
        }
    }

    // -----------------------------
    // 后台发送任务 (采用Peek重试机制，绝不丢消息)
    // -----------------------------
    private void StartSendLoop()
    {
        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                // 先 Peek，如果不成功发送就不 Dequeue
                if (sendQueue.TryPeek(out var msg))
                {
                    if (stream != null && client?.Connected == true)
                    {
                        try
                        {
                            var bytes = Encoding.UTF8.GetBytes(msg);
                            await stream.WriteAsync(bytes, cts.Token);
                            await stream.FlushAsync(cts.Token);
                            
                            // 发送成功后才从队列正式移除
                            sendQueue.TryDequeue(out _); 
                        }
                        catch
                        {
                            // 发生异常说明断线了，等待连接管理器恢复
                            await Task.Delay(1000, cts.Token);
                        }
                    }
                    else
                    {
                        // 队列有数据但没连接，等待重连
                        await Task.Delay(1000, cts.Token);
                    }
                }
                else
                {
                    // 队列为空，休息一下
                    await Task.Delay(50, cts.Token);
                }
            }
        });
    }

    // -----------------------------
    // 后台接收任务 (严格处理粘包)
    // -----------------------------
    private void StartReceiveLoop()
    {
        _ = Task.Run(async () =>
        {
            var buffer = new byte[4096];
            var sb = new StringBuilder();

            while (!cts.IsCancellationRequested)
            {
                // 缓存当前的stream引用，防止在读取时被重连逻辑置空
                var currentStream = stream;
                if (currentStream == null || client?.Connected != true)
                {
                    await Task.Delay(500, cts.Token);
                    continue;
                }

                try
                {
                    int read = await currentStream.ReadAsync(buffer.AsMemory(), cts.Token);
                    
                    if (read == 0) // Server 主动断开了连接
                    {
                        Console.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [TcpClientBot] 服务端主动断开连接");
                        client?.Close();
                        await Task.Delay(1000, cts.Token);
                        continue; 
                    }
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, read));

                    // 处理粘包：只要缓冲区里有回车符，就拆分出来
                    string all = sb.ToString();
                    int idx;
                    while ((idx = all.IndexOf('\n')) >= 0)
                    {
                        var line = all[..idx].TrimEnd('\r'); 
                        if (!string.IsNullOrEmpty(line))
                        {
                            // 触发事件
                            MessageReceived?.Invoke(line);
                        }
                        
                        all = all[(idx + 1)..]; // 剩下的部分
                    }

                    sb.Clear();
                    sb.Append(all); // 把不够一行的数据放回sb等待下一次读取
                }
                catch
                {
                    // IO断开或取消
                    await Task.Delay(500, cts.Token);
                }
            }
        });
    }

    private static string AddNewLine(string msg) => msg.EndsWith("\n") ? msg : msg + "\n";

    public void Dispose()
    {
        cts.Cancel();
        try { stream?.Close(); } catch { }
        try { client?.Close(); } catch { }
        GC.SuppressFinalize(this);
    }
}


// using System;
// using System.Net.Sockets;
// using System.Text;
// using System.Threading;
// using System.Threading.Tasks;
// using System.Collections.Concurrent;
// using System.Text.Json;
// using StardewModdingAPI;

// namespace XDBot;
// public class TcpClientBot : IDisposable
// {
//     private readonly string host;
//     private readonly int port;

//     private TcpClient client;
//     private NetworkStream stream;

//     private readonly CancellationTokenSource cts = new();
//     private readonly ConcurrentQueue<string> sendQueue = new();
//     private readonly SemaphoreSlim sendLock = new(1, 1);

//     private bool initialized = false;
//     private readonly object initLock = new();

//     public event Action<string> MessageReceived;

//     public TcpClientBot(string host, int port)
//     {
//         this.host = host;
//         this.port = port;
//         // 不连接，等待第一次 Send
//     }

//     // -----------------------------
//     // Lazy Connect
//     // -----------------------------
//     private void InitCheck()
//     {
//         if (initialized) return;

//         lock (initLock)
//         {
//             if (initialized) return;

//             StartConnectionManager();
//             StartSendLoop();
//             StartReceiveLoop();

//             initialized = true;
//         }
//     }

//     // -----------------------------
//     // 发送接口（线程安全）
//     // -----------------------------
//     public void Send(string msg)
//     {
//         InitCheck();
//         sendQueue.Enqueue(AddNewLine(msg));
//     }

//     public void SendJson(object jsonObj)
//     {
//         string json = JsonSerializer.Serialize(jsonObj);
//         Send(json);
//     }

//     // -----------------------------
//     // 自动重连任务
//     // -----------------------------
//     private void StartConnectionManager()
//     {
//         _ = Task.Run(async () =>
//         {
//             while (!cts.IsCancellationRequested)
//             {
//                 if (client == null || !IsConnected(client))
//                 {
//                     await Connect();
//                 }

//                 await Task.Delay(1000);
//             }
//         });
//     }

//     private async Task Connect()
//     {
//         try { client?.Close(); } catch { }

//         client = new TcpClient();

//         try
//         {
//             await client.ConnectAsync(host, port);
//             stream = client.GetStream();

//             var id = AddNewLine("{\"client\":\"STARDEW\"}");
//             var bytes = Encoding.UTF8.GetBytes(id);
//             await stream.WriteAsync(bytes);
//         }
//         catch
//         {
//             // 连接失败，等待下一次自动重连
//         }
//     }

//     // -----------------------------
//     // 后台发送任务
//     // -----------------------------
//     private void StartSendLoop()
//     {
//         _ = Task.Run(async () =>
//         {
//             while (!cts.IsCancellationRequested)
//             {
//                 if (sendQueue.TryDequeue(out var msg))
//                 {
//                     await sendLock.WaitAsync();
//                     try
//                     {
//                         if (stream != null && IsConnected(client))
//                         {
//                             XDTools.Log($"sendQueue: send {msg}", LogLevel.Debug);
//                             var bytes = Encoding.UTF8.GetBytes(msg);
//                             await stream.WriteAsync(bytes);
//                         }
//                         else
//                         {
//                             sendQueue.Enqueue(msg);
//                             await Task.Delay(500);
//                         }
//                     }
//                     finally
//                     {
//                         sendLock.Release();
//                     }
//                 }
//                 else
//                 {
//                     await Task.Delay(10);
//                 }
//             }
//         });
//     }

//     // -----------------------------
//     // 后台接收任务
//     // -----------------------------
//     private void StartReceiveLoop()
//     {
//         _ = Task.Run(async () =>
//         {
//             var buffer = new byte[4096];
//             var sb = new StringBuilder();

//             while (!cts.IsCancellationRequested)
//             {
//                 if (stream == null || !IsConnected(client))
//                 {
//                     await Task.Delay(200);
//                     continue;
//                 }

//                 int read = 0;
//                 try
//                 {
//                     read = await stream.ReadAsync(buffer.AsMemory(), cts.Token);
//                 }
//                 catch
//                 {
//                     continue;
//                 }

//                 if (read == 0)
//                     continue;

//                 sb.Append(Encoding.UTF8.GetString(buffer, 0, read));

//                 string all = sb.ToString();
//                 int idx;
//                 while ((idx = all.IndexOf('\n')) >= 0)
//                 {
//                     var line = all[..idx];
//                     if (line.Length > 0)
//                         MessageReceived?.Invoke(line);

//                     all = all[(idx + 1)..];
//                 }

//                 sb.Clear();
//                 sb.Append(all);
//             }
//         });
//     }

//     private static string AddNewLine(string msg) => msg.EndsWith("\n") ? msg : msg + "\n";

//     private static bool IsConnected(TcpClient c)
//     {
//         try
//         {
//             return c != null && c.Client != null && c.Client.Connected;
//         }
//         catch { return false; }
//     }

//     public void Dispose()
//     {
//         cts.Cancel();
//         try { client?.Close(); } catch { }
//         GC.SuppressFinalize(this);
//     }
// }



// using System;
// using System.Net.Sockets;
// using System.Text;
// using System.Threading;
// using System.Threading.Tasks;
// using System.Collections.Concurrent;

// namespace XDBot;
// public class TcpClientBot : IDisposable
// {
//     private readonly string host;
//     private readonly int port;

//     private TcpClient client;
//     private NetworkStream stream;

//     private readonly CancellationTokenSource cts = new();
//     private readonly ConcurrentQueue<string> sendQueue = new();
//     private readonly SemaphoreSlim sendLock = new(1, 1);

//     public event Action<string> MessageReceived;

//     public TcpClientBot(string host, int port)
//     {
//         this.host = host;
//         this.port = port;

//         StartConnectionManager();
//         StartSendLoop();
//         StartReceiveLoop();
//     }

//     // -----------------------------
//     // 发送接口（线程安全）
//     // -----------------------------
//     public void Send(string msg)
//     {
//         sendQueue.Enqueue(msg + "\n");
//     }

//     // -----------------------------
//     // 自动重连任务
//     // -----------------------------
//     private void StartConnectionManager()
//     {
//         _ = Task.Run(async () =>
//         {
//             while (!cts.IsCancellationRequested)
//             {
//                 if (client == null || !IsConnected(client))
//                 {
//                     await Connect();
//                 }

//                 await Task.Delay(1000);
//             }
//         });
//     }

//     private async Task Connect()
//     {
//         try
//         {
//             client?.Close();
//         }
//         catch { }

//         client = new TcpClient();

//         try
//         {
//             await client.ConnectAsync(host, port);
//             stream = client.GetStream();

//             // 发送身份
//             var id = "{\"client\":\"STARDEW\"}\n";
//             var bytes = Encoding.UTF8.GetBytes(id);
//             await stream.WriteAsync(bytes);

//             Console.WriteLine("Connected.");
//         }
//         catch
//         {
//             Console.WriteLine("Connect failed, retrying...");
//         }
//     }

//     // -----------------------------
//     // 后台发送任务
//     // -----------------------------
//     private void StartSendLoop()
//     {
//         _ = Task.Run(async () =>
//         {
//             while (!cts.IsCancellationRequested)
//             {
//                 if (sendQueue.TryDequeue(out var msg))
//                 {
//                     await sendLock.WaitAsync();
//                     try
//                     {
//                         if (stream != null && IsConnected(client))
//                         {
//                             var bytes = Encoding.UTF8.GetBytes(msg);
//                             await stream.WriteAsync(bytes);
//                         }
//                         else
//                         {
//                             // 连接断开，消息留在队列中等待重连
//                             sendQueue.Enqueue(msg);
//                             await Task.Delay(500);
//                         }
//                     }
//                     finally
//                     {
//                         sendLock.Release();
//                     }
//                 }
//                 else
//                 {
//                     await Task.Delay(10);
//                 }
//             }
//         });
//     }

//     // -----------------------------
//     // 后台接收任务
//     // -----------------------------
//     private void StartReceiveLoop()
//     {
//         _ = Task.Run(async () =>
//         {
//             var buffer = new byte[4096];
//             var sb = new StringBuilder();

//             while (!cts.IsCancellationRequested)
//             {
//                 if (stream == null || !IsConnected(client))
//                 {
//                     await Task.Delay(200);
//                     continue;
//                 }

//                 int read = 0;
//                 try
//                 {
//                     read = await stream.ReadAsync(buffer, 0, buffer.Length);
//                 }
//                 catch
//                 {
//                     continue;
//                 }

//                 if (read == 0)
//                     continue;

//                 sb.Append(Encoding.UTF8.GetString(buffer, 0, read));

//                 string all = sb.ToString();
//                 int idx;
//                 while ((idx = all.IndexOf('\n')) >= 0)
//                 {
//                     var line = all[..idx];
//                     if (line.Length > 0)
//                         MessageReceived?.Invoke(line);

//                     all = all[(idx + 1)..];
//                 }

//                 sb.Clear();
//                 sb.Append(all);
//             }
//         });
//     }

//     private static bool IsConnected(TcpClient c)
//     {
//         try
//         {
//             return c != null && c.Client != null && c.Client.Connected;
//         }
//         catch { return false; }
//     }

//     public void Dispose()
//     {
//         cts.Cancel();
//         try { client?.Close(); } catch { }
//     }
// }











// using System;
// using System.Net.Sockets;
// using System.Text;
// using System.Threading;
// using System.Threading.Tasks;

// namespace XDBot;
// // var client = new TcpClientBot("127.0.0.1", 9000);
// // await client.SendAsync("Hello Python");


// public class TcpClientBot : IDisposable
// {
//     private TcpClient client;
//     private NetworkStream stream;
//     private readonly string host;
//     private readonly int port;
//     // private readonly object connectLock = new();
//     private CancellationTokenSource receiveCts;

//     public event Action<string> MessageReceived;

//     public TcpClientBot(string host, int port)
//     {
//         this.host = host;
//         this.port = port;
//         // 异步构造不安全，因此不在构造函数里 await
//         // Connect();
//     }

//     public void Connect()
//     {
//         client = new TcpClient();
//         client.Connect(host, port);
//         stream = client.GetStream();

//         // 发送身份
//         var id = AddNewLine("{\"client\":\"STARDEW\"}");
//         var bytes = Encoding.UTF8.GetBytes(id);
//         stream.Write(bytes, 0, bytes.Length);
//         StartReceiveLoop();
//     }

//     public async Task CheckConnected()
//     {
//         if (client == null || !client.Connected)
//         {
//             Connect();
//             await Task.CompletedTask;
//         }
//     }

//     public async Task Send(string msg)
//     {
//         await CheckConnected();
//         var msg2 = AddNewLine(msg);
//         var bytes = Encoding.UTF8.GetBytes(msg2);

//         try
//         {
//             await stream.WriteAsync(bytes.AsMemory(), CancellationToken.None);
//         }
//         catch
//         {
//             // 自动重连
//             await CheckConnected();
//             // 重发
//             // await stream.WriteAsync(bytes, 0, bytes.Length);
//             await stream.WriteAsync(bytes.AsMemory(), CancellationToken.None);
//         }
//     }

//     private void StartReceiveLoop()
//     {
//         // 取消旧的接收任务（如果有）
//         receiveCts?.Cancel();
//         receiveCts = new CancellationTokenSource();
//         var ct = receiveCts.Token;

//         _ = Task.Run(async () =>
//         {
//             var buffer = new byte[4096];
//             var sb = new StringBuilder();

//             try
//             {
//                 while (!ct.IsCancellationRequested && client != null && client.Connected)
//                 {
//                     int read;
//                     try
//                     {
//                         read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
//                     }
//                     catch
//                     {
//                         // 读取异常（可能断线）
//                         break;
//                     }

//                     if (read == 0) break; // 远端关闭连接

//                     var chunk = Encoding.UTF8.GetString(buffer, 0, read);
//                     sb.Append(chunk);

//                     // 按换行分割完整消息（保留可能的半包）
//                     string all = sb.ToString();
//                     int idx;
//                     while ((idx = all.IndexOf('\n')) >= 0)
//                     {
//                         // var line = all[..idx].TrimEnd('\r'); // 去掉 \r\n 的 \r
//                         var line = all[..idx];
//                         if (line.Length > 0)
//                         {
//                             // 触发事件（不包含换行）
//                             try { MessageReceived?.Invoke(line); } catch { }
//                         }
//                         all = all[(idx + 1)..];
//                     }

//                     // 把剩余不完整部分保留到 sb
//                     sb.Clear();
//                     sb.Append(all);
//                 }
//             }
//             finally
//             {
//                 // 连接断开或退出接收循环
//                 try { client?.Close(); } catch { }
//             }
//         }, ct);
//     }


//     public void Disconnect()
//     {
//         receiveCts?.Cancel();
//         try { client?.Close(); } catch { }
//     }

//     public void Dispose()
//     {
//         Disconnect();
//         receiveCts?.Dispose();
//     }

//     private static string AddNewLine(string msg) => msg.EndsWith("\n") ? msg : msg + "\n";
//     // private static string AddNewLine(string msg) {
//     //     return msg.EndsWith("\n") ? msg : msg + "\n";
//     // }

    
// }


