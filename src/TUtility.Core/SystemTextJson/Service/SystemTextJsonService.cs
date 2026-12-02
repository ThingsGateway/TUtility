
using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace TUtility.Json.Extension;

/// <summary>
/// System.Text.Json 扩展
/// </summary>
public class SystemTextJsonService
{
    /// <summary>供归池写入器解除调用方缓冲区引用；仅作占位，不接收序列化输出。</summary>
    private static readonly ArrayBufferWriter<byte> _detachedOutput = new();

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
    /// <summary>串行发布默认解析器、转换器及由它们生成的选项缓存。</summary>
    private static readonly object _registrationLock = new();
    /// <summary>由集成程序集注册的转换器快照，基础库不引用具体协议或日志类型。</summary>
    private static JsonConverter[] _additionalConverters = [];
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
    /// <para>遵循宿主的反射开关；关闭反射且未提供解析器时使用基础静态合同，使选项仍可冻结。</para>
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
        if (JsonSerializer.IsReflectionEnabledByDefault)
            options.TypeInfoResolverChain.Add(new DefaultJsonTypeInfoResolver());
        else
            options.TypeInfoResolver ??= FoundationJsonSerializerContext.Default;

        AddConverter<SystemTextJsonLocalTimeConverter>(options, static () => new SystemTextJsonLocalTimeConverter());

        AddConverter<SystemTextJsonByteArrayToNumberArrayConverter>(options, static () => new SystemTextJsonByteArrayToNumberArrayConverter());
        AddConverter<SystemTextJsonJsonElementConverter>(options, static () => new SystemTextJsonJsonElementConverter());
        AddConverter<SystemTextJsonXmlElementConverter>(options, static () => new SystemTextJsonXmlElementConverter());
        AddConverter<SystemTextJsonXElementConverter>(options, static () => new SystemTextJsonXElementConverter());


        AddConverter<SystemTextJsonEncodingConverter>(options, static () => new SystemTextJsonEncodingConverter());
        foreach (var converter in Volatile.Read(ref _additionalConverters))
        {
            if (!options.Converters.Any(item => item.GetType() == converter.GetType()))
                options.Converters.Add(converter);
        }
    }

    /// <summary>
    /// 向 JsonSerializerOptions 添加 默认的 JsonSerializerContext
    /// </summary>
    /// <param name="options"></param>
    public static JsonSerializerOptions AddResolver(JsonSerializerOptions options)
    {
        foreach (var item in Volatile.Read(ref _addedResolvers))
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

        foreach (var item in Volatile.Read(ref _addedResolvers))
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
    internal static IReadOnlyList<JsonSerializerContext> _addedResolvers = Array.Empty<JsonSerializerContext>();
    /// <summary>
    /// 添加默认解析器。
    /// </summary>
    /// <param name="jsonSerializerContext">JSON 序列化上下文。</param>
    public static void AddDefaultResolver(JsonSerializerContext jsonSerializerContext)
    {
        ArgumentNullException.ThrowIfNull(jsonSerializerContext);

        lock (_registrationLock)
        {
            for (int i = 0; i < _addedResolvers.Count; i++)
            {
                if (ReferenceEquals(_addedResolvers[i], jsonSerializerContext) || _addedResolvers[i].GetType() == jsonSerializerContext.GetType())
                    return;
            }
            Volatile.Write(ref _addedResolvers, [.. _addedResolvers, jsonSerializerContext]);
            lock (_optionsCache)
            {
                _optionsCache.Clear();
                Default = new();
            }
        }
    }

    /// <summary>注册集成层的默认转换器，并刷新随后创建的默认服务和选项。</summary>
    /// <param name="converter">可由多个序列化调用安全共享的转换器。</param>
    public static void AddDefaultConverter(JsonConverter converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        lock (_registrationLock)
        {
            if (_additionalConverters.Any(item => item.GetType() == converter.GetType())) return;
            Volatile.Write(ref _additionalConverters, [.. _additionalConverters, converter]);
            lock (_optionsCache)
            {
                _optionsCache.Clear();
                Default = new();
            }
        }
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
        if (string.IsNullOrEmpty(json)) return null;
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
    /// <para>未指定选项时沿用默认服务的生成合同、命名和数值规则。</para>
    /// </summary>
    /// <param name="sequence">JSON 元素。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static T FromSystemTextJsonString<T>(ReadOnlySequence<byte> sequence, JsonSerializerOptions? options = null)
    {
        var reader = new Utf8JsonReader(sequence);
        return JsonSerializer.Deserialize<T>(ref reader, options ?? Default.JsonSerializerOptions);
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
    /// <para>未指定选项时沿用默认服务的生成合同、命名和数值规则。</para>
    /// </summary>
    /// <param name="reader">JSON 元素。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static T FromSystemTextJsonString<T>(Utf8JsonReader reader, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize<T>(ref reader, options ?? Default.JsonSerializerOptions);
    }
    /// <summary>
    /// 反序列化 JSON 元素。
    /// <para>未指定选项时沿用默认服务的生成合同、命名和数值规则。</para>
    /// </summary>
    /// <param name="reader">JSON 元素。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public static object FromSystemTextJsonString(Utf8JsonReader reader, Type type, JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize(ref reader, type, options ?? Default.JsonSerializerOptions);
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
    /// 使用当前服务的选项将对象序列化为 JSON 字符串。
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public string ToSystemTextJsonString(object item, bool indented = true, bool ignoreNull = true)
    {
        var options = ignoreNull ? indented ? IgnoreNullIndentedOptions : IgnoreNullNoneIndentedOptions : indented ? IndentedOptions : NoneIndentedOptions;
        return JsonSerializer.Serialize(item, item?.GetType() ?? typeof(object), options);
    }

    /// <summary>
    /// 将对象写为 UTF-8 JSON，缓冲区由调用方持有和释放。
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code", Justification = "<Pending>")]
    [UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.", Justification = "<Pending>")]
    public void WriteSystemTextJson(IBufferWriter<byte> buffer, object item, bool indented = true, bool ignoreNull = true)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var options = ignoreNull ? indented ? IgnoreNullIndentedOptions : IgnoreNullNoneIndentedOptions : indented ? IndentedOptions : NoneIndentedOptions;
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
            writer.Reset(_detachedOutput);
            writerPool.Add(writer);
        }
        catch
        {
            writer.Dispose();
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
