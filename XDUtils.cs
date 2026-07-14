using System;
using System.Text.Json;
using System.Collections.Generic;

namespace XDBot;

public class XDUtils {
    private static readonly Dictionary<Type, Func<JsonElement, object>> Converters = new() {
        { typeof(string), e => e.GetString() },
        { typeof(int), e => e.GetInt32() },
        { typeof(long), e => e.GetInt64() },
        { typeof(bool), e => e.GetBoolean() },
        { typeof(double), e => e.GetDouble() },
        { typeof(DateTime), e => e.GetDateTime() },
        { typeof(Guid), e => e.GetGuid() }
    };

    public static (string command, string prefix) ExtractCommand(string s, string trigger = "@") {
        if (string.IsNullOrEmpty(s))
            return (null, null);

        int idx = s.ToLower().IndexOf(trigger.ToLower());
        if (idx == -1)
            return (null, null);

        // string command = s.Substring(idx + trigger.Length);
        // string prefix = s.Substring(0, idx);
        string command = s[(idx + trigger.Length)..];
        string prefix = s[..idx];

        return (command, prefix);
    }

    public static (string node, string rest) GetNextNode(string input)
    {
        if (string.IsNullOrEmpty(input))
            return (string.Empty, string.Empty);

        int i = input.IndexOf(' ');
        if (i < 0)
            return (input, string.Empty);

        string node = input[..i];
        string rest = input[(i + 1)..].TrimStart();

        return (node, rest);
    }


    public static (string message, string color) ExtractEndColor(string s) {
        if (string.IsNullOrEmpty(s))
            return ("", null);

        const string ColorDelimiter = " [";
        const char ColorEndMarker = ']';

        if (s[^1] != ColorEndMarker)
            return (s, null);

        int idx = s.LastIndexOf(ColorDelimiter);
        if (idx == -1)
            return (s, null);

        string message = s[..idx];
        
        int colorStart = idx + ColorDelimiter.Length;
        int colorLength = s.Length - (colorStart + 1);
        string color = s.Substring(colorStart, colorLength);

        return (message, color);
    }

    public static string ToSafeFileNameStrict(string input) {
        char[] invalidChars = System.IO.Path.GetInvalidFileNameChars();

        var builder = new System.Text.StringBuilder(input.Length);
        foreach (char c in input)
        {
            // 去掉控制字符
            if (char.IsControl(c))
                continue;

            // 替换非法字符
            if (Array.IndexOf(invalidChars, c) >= 0)
                builder.Append('_');
            else
                builder.Append(c);
        }

        string result = builder.ToString().Trim();

        // Windows 文件名最长 255 字符
        if (result.Length > 32)
            result = result[..32];

        return result;
    }
    public static JsonElement ParseRootElement(string json){
        // JsonDocument 必须使用 using 或手动 Dispose
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    public static T DictGet<T>(JsonElement element, string propertyName, T defaultValue = default) {
        if (!element.TryGetProperty(propertyName, out var value))
            return defaultValue;

        if (Converters.TryGetValue(typeof(T), out var converter)) {
            try {
                return (T)converter(value);
            }
            catch {
                return defaultValue;
            }
        }
        return defaultValue;
    }



    /// <summary>
    /// 简单线程安全批量缓冲工具：
    /// - 支持按时间间隔批量保存
    /// - 保存失败不丢数据（会回退）
    /// - 提供 Flush 和 Add 方法
    /// - 保存方式由外部注入（Action&lt;List&lt;T&gt;&gt;）
    /// </summary>
    public sealed class BatchBuffer<T> : IDisposable
    {
        private readonly object sync = new object();
        private readonly bool deduplicate;
        private readonly double saveIntervalSeconds;

        // buffer: 当 deduplicate 为 true 时使用 HashSet，否则使用 List
        private HashSet<T> setBuffer;
        private List<T> listBuffer;

        private DateTime lastSave;
        private Action<List<T>> batchFunc;
        private bool disposed;

        /// <summary>
        /// 构造
        /// </summary>
        /// <param name="batchFunc">接收 batch 的回调（同步执行）</param>
        /// <param name="saveIntervalSeconds">保存间隔（秒），达到间隔时在 Add 时触发 Flush</param>
        /// <param name="deduplicate">是否去重</param>
        public BatchBuffer(Action<List<T>> batchFunc, double saveIntervalSeconds = 10, bool deduplicate = false)
        {
            this.batchFunc = batchFunc ?? throw new ArgumentNullException(nameof(batchFunc));
            this.saveIntervalSeconds = Math.Max(0, saveIntervalSeconds);
            this.deduplicate = deduplicate;

            if (deduplicate) setBuffer = new HashSet<T>();
            else listBuffer = new List<T>();

            lastSave = DateTime.UtcNow;
        }

        public BatchBuffer()
        {
        }

        /// <summary>
        /// 允许动态更新回调（线程安全）
        /// </summary>
        public void SetCallback(Action<List<T>> callback)
        {
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            lock (sync)
            {
                batchFunc = callback;
            }
        }

        /// <summary>
        /// 添加一项；若达到保存间隔则触发一次 Flush（在锁内调用 FlushNoLock）
        /// </summary>
        public void Add(T item)
        {
            if (disposed) throw new ObjectDisposedException(nameof(BatchBuffer<T>));

            lock (sync)
            {
                AddToBufferNoLock(item);

                if ((DateTime.UtcNow - lastSave).TotalSeconds >= saveIntervalSeconds)
                {
                    FlushNoLock();
                }
            }
        }

        /// <summary>
        /// 强制刷新（线程安全）
        /// </summary>
        public void Flush()
        {
            if (disposed) return;
            lock (sync)
            {
                FlushNoLock();
            }
        }

        /// <summary>
        /// 内部：在持有锁的情况下将 item 加入缓冲
        /// </summary>
        private void AddToBufferNoLock(T item)
        {
            if (deduplicate)
            {
                setBuffer.Add(item);
            }
            else
            {
                listBuffer.Add(item);
            }
        }

        /// <summary>
        /// 内部：在持有锁的情况下执行刷新逻辑（不再加锁）
        /// </summary>
        private void FlushNoLock()
        {
            // 如果没有数据直接返回
            if ((deduplicate && (setBuffer == null || setBuffer.Count == 0)) ||
                (!deduplicate && (listBuffer == null || listBuffer.Count == 0)))
            {
                lastSave = DateTime.UtcNow;
                return;
            }

            // 复制 batch 并清空原缓冲（先清空以避免重复保存）
            List<T> batch;
            if (deduplicate)
            {
                batch = new List<T>(setBuffer);
                setBuffer.Clear();
            }
            else
            {
                batch = new List<T>(listBuffer);
                listBuffer.Clear();
            }

            // 调用回调（同步），若失败则回退数据
            try
            {
                // 读取回调引用（避免在回调期间被替换）
                var callback = batchFunc;
                callback?.Invoke(batch);
                lastSave = DateTime.UtcNow;
            }
            catch (Exception ex)
            {
                // 保存失败：回退数据到缓冲（保持原有顺序尽量不变）
                try
                {
                    if (deduplicate)
                    {
                        // 回退到 setBuffer（HashSet 自动去重）
                        foreach (var item in batch) setBuffer.Add(item);
                    }
                    else
                    {
                        // 将失败的 batch 插回到 listBuffer 的前面，保持先入先出
                        // 注意：这里我们把 batch 放回到头部，原来的 listBuffer 已经为空或包含新数据
                        // 为简单起见，先把现有数据保存到临时列表，再把 batch 放回，再把原数据追加回去
                        if (listBuffer.Count == 0)
                        {
                            listBuffer.AddRange(batch);
                        }
                        else
                        {
                            var tmp = new List<T>(listBuffer);
                            listBuffer.Clear();
                            listBuffer.AddRange(batch);
                            listBuffer.AddRange(tmp);
                        }
                    }
                }
                catch
                {
                    // 回退也失败时，尽量不抛出，记录到控制台
                    Console.Error.WriteLine($"[BatchBuffer] flush failed and rollback failed: {ex}");
                }

                // 把异常信息输出（调用方可在回调内处理日志）
                Console.Error.WriteLine($"[BatchBuffer] flush failed for batch (count={batch.Count}): {ex}");
            }
        }

        /// <summary>
        /// Dispose 时尝试一次保存剩余数据
        /// </summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            lock (sync)
            {
                try
                {
                    FlushNoLock();
                }
                catch
                {
                    // 忽略 Dispose 中的异常
                }
            }
        }
    }
    
}

