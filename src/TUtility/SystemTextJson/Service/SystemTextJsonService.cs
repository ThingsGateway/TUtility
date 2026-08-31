//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------
using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using TouchSocket.Core;

namespace TUtility.Json.Extension;

/// <summary>
/// System.Text.Json 扩展
/// </summary>
public class SystemTextJsonService
{
    /// <summary>
    /// 复用生成缩进 JSON 的写入器，避免高频消息序列化反复创建写入器对象。
    /// </summary>
    private readonly ConcurrentBag<Utf8JsonWriter> _indentedWriterPool = new();

    /// <summary>
    /// 复用生成紧凑 JSON 的写入器，确保不同写入选项不会交叉使用。
    /// </summary>
    private readonly ConcurrentBag<Utf8JsonWriter> _noneIndentedWriterPool = new();

    /// <summary>
    /// 选项缓存。
    /// </summary>
    private static readonly Dictionary<string, JsonSerializerOptions> _optionsCache;
    /// <summary>
    /// 默认实例。
    /// </summary>
    public static SystemTextJsonService Default { get; private set; }
    static SystemTextJsonService()
    {
        _optionsCache = new(StringComparer.Ordinal);
        Default = new();
    }

    /// <summary>
    /// 获取 JSON 序列化选项。
    /// </summary>
    /// <param name="writeIndented">是否缩进。</param>
    /// <param name="ignoreNull">是否忽略空值。</param>
    /// <param name="camelCase">是否使用驼峰命名。</param>
    /// <returns>JSON 序列化选项。</returns>
    public static JsonSerializerOptions GetOptions(bool writeIndented, bool ignoreNull, bool camelCase = false)
    {
        var key = $"{writeIndented}_{ignoreNull}_{camelCase}";
        lock (_optionsCache)
        {
            if (_optionsCache.TryGetValue(key, out var options))
                return new JsonSerializerOptions(options);

            options = CreateBaseOptions();
            options.WriteIndented = writeIndented;
            options.DefaultIgnoreCondition = ignoreNull
                ? JsonIgnoreCondition.WhenWritingNull
                : JsonIgnoreCondition.Never;
            options.PropertyNamingPolicy = camelCase ? JsonNamingPolicy.CamelCase : null;
            options.PropertyNameCaseInsensitive = true;
            options.MakeReadOnly();
            _optionsCache[key] = options;
            return new JsonSerializerOptions(options);
        }
    }


    /// <summary>
    /// 创建基础 JSON 序列化选项。
    /// </summary>
    /// <returns>JSON 序列化选项。</returns>
    private static JsonSerializerOptions CreateBaseOptions()
    {
        var options = new JsonSerializerOptions()
        {
        };
        SetOptions(options);
        return options;
    }

    /// <summary>
    /// 设置 JSON 序列化选项。
    /// </summary>
    /// <param name="options">JSON 序列化选项。</param>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static void SetOptions(JsonSerializerOptions options)
    {
        options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.PropertyNameCaseInsensitive = true;
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals;
        // 添加默认反射 resolver（fallback）
        options.TypeInfoResolverChain.Add(new DefaultJsonTypeInfoResolver());

        AddConverter<SystemTextJsonLocalTimeConverter>(options, static () => new SystemTextJsonLocalTimeConverter());

        AddConverter<SystemTextJsonByteArrayToNumberArrayConverter>(options, static () => new SystemTextJsonByteArrayToNumberArrayConverter());
        AddConverter<SystemTextJsonJsonElementConverter>(options, static () => new SystemTextJsonJsonElementConverter());
        AddConverter<SystemTextJsonXmlElementConverter>(options, static () => new SystemTextJsonXmlElementConverter());
        AddConverter<SystemTextJsonXElementConverter>(options, static () => new SystemTextJsonXElementConverter());


        AddConverter<SystemTextJsonEncodingConverter>(options, static () => new SystemTextJsonEncodingConverter());
        AddConverter<JsonStringEnumConverter<LogLevel>>(options, static () => new JsonStringEnumConverter<LogLevel>());
    }

    /// <summary>
    /// 向 JsonSerializerOptions 添加 默认的 JsonSerializerContext
    /// </summary>
    /// <param name="options"></param>
    public static JsonSerializerOptions AddResolver(JsonSerializerOptions options)
    {
        foreach (var item in _addedResolvers)
        {
            options = AddResolver(options, item);
        }
        options = AddResolver(options, FoundationJsonSerializerContext.Default);
        return options;
    }

    /// <summary>
    /// 读取时使用的默认配置
    /// </summary>
    public JsonSerializerOptions JsonSerializerOptions { get; private set; }

    /// <summary>
    /// 默认Json规则（带缩进）
    /// </summary>
    public JsonSerializerOptions IndentedOptions { get; private set; }

    /// <summary>
    /// 默认Json规则（无缩进）
    /// </summary>
    public JsonSerializerOptions NoneIndentedOptions { get; private set; }


    /// <summary>
    /// 默认Json规则（带缩进）
    /// </summary>
    public JsonSerializerOptions IgnoreNullIndentedOptions { get; private set; }

    /// <summary>
    /// 默认Json规则（无缩进）
    /// </summary>
    public JsonSerializerOptions IgnoreNullNoneIndentedOptions { get; private set; }

    /// <summary>
    /// 初始化 SystemTextJsonService 实例。
    /// </summary>
    public SystemTextJsonService()
    {
        IndentedOptions = GetOptions(true, false);
        NoneIndentedOptions = GetOptions(false, false);
        IgnoreNullIndentedOptions = GetOptions(true, true);
        IgnoreNullNoneIndentedOptions = GetOptions(false, true);


        JsonSerializerOptions = new JsonSerializerOptions(CreateBaseOptions());
        JsonSerializerOptions.WriteIndented = false;
        JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;

        foreach (var item in _addedResolvers)
        {
            AddResolver(item);
        }
        AddResolver(FoundationJsonSerializerContext.Default);
    }


    /// <summary>
    /// 添加转换器。
    /// </summary>
    /// <typeparam name="TConverter">转换器类型。</typeparam>
    /// <param name="options">JSON 序列化选项。</param>
    /// <param name="converterFactory">转换器工厂。</param>
    private static void AddConverter<TConverter>(JsonSerializerOptions options, Func<TConverter> converterFactory)
        where TConverter : JsonConverter
    {
        var converters = options.Converters;

        for (int i = 0; i < converters.Count; i++)
        {
            if (converters[i] is TConverter)
                return;
        }

        converters.Add(converterFactory());
    }
    /// <summary>
    /// 已添加的解析器列表。
    /// </summary>
    internal static ConcurrentList<JsonSerializerContext> _addedResolvers = new();
    /// <summary>
    /// 添加默认解析器。
    /// </summary>
    /// <param name="jsonSerializerContext">JSON 序列化上下文。</param>
    public static void AddDefaultResolver(JsonSerializerContext jsonSerializerContext)
    {
        ArgumentNullException.ThrowIfNull(jsonSerializerContext);

        for (int i = 0; i < _addedResolvers.Count; i++)
        {
            if (ReferenceEquals(_addedResolvers[i], jsonSerializerContext) || _addedResolvers[i].GetType() == jsonSerializerContext.GetType())
                return;
        }
        _addedResolvers.Add(jsonSerializerContext);
        Default = new();
    }
    /// <summary>
    /// 添加解析器。
    /// </summary>
    /// <param name="jsonSerializerContext">JSON 序列化上下文。</param>
    public void AddResolver(JsonSerializerContext jsonSerializerContext)
    {
        IndentedOptions = AddResolver(IndentedOptions, jsonSerializerContext);
        NoneIndentedOptions = AddResolver(NoneIndentedOptions, jsonSerializerContext);
        IgnoreNullIndentedOptions = AddResolver(IgnoreNullIndentedOptions, jsonSerializerContext);
        IgnoreNullNoneIndentedOptions = AddResolver(IgnoreNullNoneIndentedOptions, jsonSerializerContext);
        JsonSerializerOptions = AddResolver(JsonSerializerOptions, jsonSerializerContext);
    }

    /// <summary>
    /// 添加解析器。
    /// </summary>
    /// <param name="options">JSON 序列化选项。</param>
    /// <param name="ctx">JSON 序列化上下文。</param>
    public static JsonSerializerOptions AddResolver(JsonSerializerOptions options, JsonSerializerContext ctx)
    {
        // 检查是否为只读
        if (options.IsReadOnly)
        {
            // 创建可变副本
            options = new JsonSerializerOptions(options);
        }

        var chain = options.TypeInfoResolverChain;

        for (int i = 0; i < chain.Count; i++)
        {
            if (ReferenceEquals(chain[i], ctx) || chain[i].GetType() == ctx.GetType())
                return options;
        }

        chain.Insert(0, ctx);
        return options;
    }

    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="json"></param>
    /// <param name="type"></param>
    /// <param name="options"></param>
    /// <returns></returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public object FromSystemTextJsonString(string json, Type type, JsonSerializerOptions? options = null)
    {
        if (json.IsNullOrEmpty()) return null;
        return JsonSerializer.Deserialize(json, type, options ?? JsonSerializerOptions)!;
    }
    /// <summary>
    /// JsonNode 反序列化
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <c>null</c>.</exception>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public object FromSystemTextJsonString(JsonNode? node, Type type, JsonSerializerOptions? options = null)
    {
        if (node == null) return null;
        // 将 JsonNode 转回字符串，再反序列化
        return JsonSerializer.Deserialize(node, type, options ?? JsonSerializerOptions)!;
    }

    /// <summary>
    /// 反序列化 JSON 元素。
    /// </summary>
    /// <param name="node">JSON 元素。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public object FromSystemTextJsonString(JsonElement node, Type type, JsonSerializerOptions? options = null)
    {
        // 将 JsonNode 转回字符串，再反序列化
        return JsonSerializer.Deserialize(node, type ?? typeof(object), options ?? JsonSerializerOptions)!;
    }
    /// <summary>
    /// 反序列化 JSON 元素。
    /// </summary>
    /// <param name="sequence">JSON 元素。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static T FromSystemTextJsonString<T>(ReadOnlySequence<byte> sequence, JsonSerializerOptions? options = null)
    {
        var reader = new Utf8JsonReader(sequence);
        return JsonSerializer.Deserialize<T>(ref reader, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="sequence"></param>
    /// <param name="type"></param>
    /// <param name="options"></param>
    /// <returns></returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public object FromSystemTextJsonString(ReadOnlySequence<byte> sequence, Type type, JsonSerializerOptions? options = null)
    {
        var reader = new Utf8JsonReader(sequence);
        return JsonSerializer.Deserialize(ref reader, type, options ?? JsonSerializerOptions)!;
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="sequence"></param>
    /// <param name="type"></param>
    /// <param name="options"></param>
    /// <returns></returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public object FromSystemTextJsonString(ReadOnlySpan<byte> sequence, Type type, JsonSerializerOptions? options = null)
    {
        var reader = new Utf8JsonReader(sequence);
        return JsonSerializer.Deserialize(ref reader, type, options ?? JsonSerializerOptions)!;
    }
    /// <summary>
    /// 反序列化 JSON 元素。
    /// </summary>
    /// <param name="reader">JSON 元素。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static T FromSystemTextJsonString<T>(Utf8JsonReader reader, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize<T>(ref reader, options);
    }
    /// <summary>
    /// 反序列化 JSON 元素。
    /// </summary>
    /// <param name="reader">JSON 元素。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static object FromSystemTextJsonString(Utf8JsonReader reader, Type type, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize(ref reader, type, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public T? FromSystemTextJsonString<T>(string? json, JsonSerializerOptions? options = null)
    {
        if (json == null) return default;
        return JsonSerializer.Deserialize<T>(json, options ?? JsonSerializerOptions);
    }

    /// <summary>
    /// 将对象序列化到调用方负责释放的池化字节块，并按缩进模式复用 JSON 写入器。
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public string ToSystemTextJsonString(object item, bool indented = true, bool ignoreNull = true)
    {
        var options = ignoreNull ? indented ? IgnoreNullIndentedOptions : IgnoreNullNoneIndentedOptions : indented ? IndentedOptions : NoneIndentedOptions;
        return JsonSerializer.Serialize(item, item?.GetType() ?? typeof(object), options);
    }

    /// <summary>
    /// 序列化
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public ByteBlock ToSystemTextJsonUtf8Bytes(object item, bool indented = true, bool ignoreNull = true)
    {
        var options = ignoreNull ? indented ? IgnoreNullIndentedOptions : IgnoreNullNoneIndentedOptions : indented ? IndentedOptions : NoneIndentedOptions;
        var buffer = new ByteBlock(1024);
        var writerPool = indented ? _indentedWriterPool : _noneIndentedWriterPool;
        Utf8JsonWriter writer;
        if (writerPool.TryTake(out var reusableWriter))
        {
            writer = reusableWriter;
            writer.Reset(buffer);
        }
        else
        {
            writer = new Utf8JsonWriter(
                buffer,
                new JsonWriterOptions
                {
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                    Indented = indented
                });
        }

        try
        {
            JsonSerializer.Serialize(writer, item, item?.GetType() ?? typeof(object), options);
            writer.Flush();
            writerPool.Add(writer);
            return buffer;
        }
        catch
        {
            writer.Dispose();
            buffer.Dispose();
            throw;
        }
    }

    /// <summary>
    /// 序列化为 JSON 元素。
    /// </summary>
    /// <param name="item">要序列化的对象。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>JSON 元素。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public JsonElement ToSystemTextJsonElement(object? item, JsonSerializerOptions? options = null)
    {
        if (item == null) return new JsonElement();
        return JsonSerializer.SerializeToElement(item, item.GetType(), options ?? NoneIndentedOptions);
    }
}
