using System.Text.Json;

using TUtility.Json.Extension;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>
/// 验证基于 JsonPathPlus 源码适配的预编译 JSONPath 查询行为。
/// </summary>
public sealed class JsonPathQueryTests
{
    /// <summary>
    /// 验证过滤器按字段内容选取目标值，不依赖数组元素顺序。
    /// </summary>
    /// <param name="payload">包含不同元素顺序的 JSON 负载。</param>
    [Theory]
    [InlineData("""
        { "devs": [{ "d": [
          { "m": "ZP_AA01_01_F", "v": 4996 },
          { "m": "ZP_AA01_01_VC", "v": 233.4 }
        ] }] }
        """)]
    [InlineData("""
        { "devs": [{ "d": [
          { "m": "ZP_AA01_01_VC", "v": 233.4 },
          { "m": "ZP_AA01_01_F", "v": 4996 }
        ] }] }
        """)]
    public void Filter_ShouldSelectValueByFieldInsteadOfArrayPosition(string payload)
    {
        var result = SelectRaw(payload, "$.devs[0].d[?(@.m == 'ZP_AA01_01_VC')].v");

        Assert.Equal("233.4", result);
    }

    /// <summary>
    /// 验证字符串引号、逻辑运算、数值比较、括号和路径存在性过滤器。
    /// </summary>
    /// <param name="path">待执行路径。</param>
    /// <param name="expected">首个匹配节点的原始 JSON。</param>
    [Theory]
    [InlineData("$.items[?(@.m == \"B\")].v", "2")]
    [InlineData("$.items[?(@.m != 'A')].v", "2")]
    [InlineData("$.items[?('B' == @.m)].v", "2")]
    [InlineData("$.items[?(@.v != '1')].m", "\"A\"")]
    [InlineData("$.items[?(@.m == 'A' || @.m == 'B')].v", "1")]
    [InlineData("$.items[?((@.v >= 2 && @.v < 3))].m", "\"B\"")]
    [InlineData("$.items[?(@['m'] == 'B')].v", "2")]
    [InlineData("$.items[?(@.m)].v", "1")]
    [InlineData("$.items[?(!@.missing)].v", "1")]
    public void Filter_ShouldSupportJsonPathPlusOperators(string path, string expected)
    {
        const string payload = """
            { "items": [
              { "m": "A", "v": 1 },
              { "m": "B", "v": 2 },
              { "v": 3 }
            ] }
            """;

        var result = SelectRaw(payload, path);

        Assert.Equal(expected, result);
    }

    /// <summary>
    /// 验证过滤器可以将根节点路径与当前候选节点字段比较。
    /// </summary>
    [Fact]
    public void Filter_ShouldResolveRootOperand()
    {
        const string payload = """
            {
              "wanted": "B",
              "items": [
                { "m": "A", "v": 1 },
                { "m": "B", "v": 2 }
              ]
            }
            """;

        var result = SelectRaw(payload, "$.items[?(@.m == $.wanted)].v");

        Assert.Equal("2", result);
    }

    /// <summary>
    /// 验证通配符、递归下降、负下标、切片和联合选择器按声明顺序返回首个匹配。
    /// </summary>
    /// <param name="path">待执行路径。</param>
    /// <param name="expected">首个匹配节点的原始 JSON。</param>
    [Theory]
    [InlineData("$.items[*].v", "1")]
    [InlineData("$.object.*", "10")]
    [InlineData("$..v", "1")]
    [InlineData("$..*", "[{ \"v\": 1 }, { \"v\": 2 }, { \"v\": 3 }]")]
    [InlineData("$.items[-1].v", "3")]
    [InlineData("$.items[1:3].v", "2")]
    [InlineData("$.items[2,0].v", "3")]
    [InlineData("$.object['second','first']", "20")]
    public void SelectFirst_ShouldSupportJsonPathPlusSelectors(string path, string expected)
    {
        const string payload = """
            {
              "items": [{ "v": 1 }, { "v": 2 }, { "v": 3 }],
              "object": { "first": 10, "second": 20 }
            }
            """;

        var result = SelectRaw(payload, path);

        Assert.Equal(expected, result);
    }

    /// <summary>
    /// 验证缺失节点与显式 null 节点具有不同的匹配结果。
    /// </summary>
    [Fact]
    public void SelectFirst_ShouldDistinguishMissingAndNull()
    {
        using var document = JsonDocument.Parse("""{ "nullable": null }""");
        Assert.True(JsonPathQuery.TryCompile("$.nullable", out var nullQuery, out _));
        Assert.True(nullQuery!.TrySelectFirst(document.RootElement, out var nullValue));
        Assert.Equal(JsonValueKind.Null, nullValue.ValueKind);

        Assert.True(JsonPathQuery.TryCompile("$.missing", out var missingQuery, out _));
        Assert.False(missingQuery!.TrySelectFirst(document.RootElement, out _));
    }

    /// <summary>
    /// 验证无效或未闭合的过滤选择器在编译阶段被拒绝。
    /// </summary>
    /// <param name="path">格式无效的路径。</param>
    [Theory]
    [InlineData("$.items[?(@.m == 'A')")]
    [InlineData("$.items[?()]")]
    [InlineData("$.items[?(@.m == )]")]
    public void TryCompile_ShouldRejectInvalidFilters(string path)
    {
        var compiled = JsonPathQuery.TryCompile(path, out var query, out var error);

        Assert.False(compiled);
        Assert.Null(query);
        Assert.NotNull(error);
    }

    /// <summary>
    /// 验证共享查询默认区分大小写，MQTT 专用选项才启用唯一忽略大小写匹配。
    /// </summary>
    [Fact]
    public void PropertyMatching_ShouldRequireExplicitCaseInsensitiveOption()
    {
        using var document = JsonDocument.Parse("""{ "Temperature": 31 }""");
        Assert.True(JsonPathQuery.TryCompile("$.temperature", out var exactQuery, out _));
        Assert.False(exactQuery!.TrySelectFirst(document.RootElement, out _));

        Assert.True(JsonPathQuery.TryCompile(
            "$.temperature",
            out var ignoreCaseQuery,
            out _,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive));
        Assert.True(ignoreCaseQuery!.TrySelectFirst(document.RootElement, out var value));
        Assert.Equal(31, value.GetInt32());
    }

    /// <summary>
    /// 验证忽略大小写匹配存在歧义时不会任意选择属性。
    /// </summary>
    [Fact]
    public void PropertyMatching_ShouldRejectAmbiguousCaseInsensitiveMatch()
    {
        using var document = JsonDocument.Parse("""{ "Temperature": 1, "temperature": 2 }""");
        Assert.True(JsonPathQuery.TryCompile(
            "$.TEMPERATURE",
            out var query,
            out _,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive));

        var found = query!.TrySelectFirst(document.RootElement, out _);

        Assert.False(found);
    }

    /// <summary>短UTF-8名称与JSON转义名称使用相同的序数忽略大小写规则，精确名称仍优先。</summary>
    [Theory]
    [InlineData("{\"温度VALUE\":31}", "$['温度value']", 31)]
    [InlineData("{\"\\u0054emperature\":32}", "$.temperature", 32)]
    [InlineData("{\"𐐀VALUE\":33}", "$['𐐨value']", 33)]
    [InlineData("{\"Temperature\":31,\"temperature\":32}", "$.temperature", 32)]
    public void PropertyMatching_PreservesUnicodeEscapesAndExactPriority(string json, string path, int expected)
    {
        using var document = JsonDocument.Parse(json);
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive), error);
        Assert.True(query!.TrySelectFirst(document.RootElement, out var value));
        Assert.Equal(expected, value.GetInt32());
    }

    /// <summary>长名称超出栈缓冲时仍准确回退，大小写歧义不能任意选取。</summary>
    [Theory]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(512)]
    public void PropertyMatching_PreservesLongNamesAndAmbiguity(int length)
    {
        var name = new string('A', length);
        var alternate = name.ToLowerInvariant();
        Assert.True(JsonPathQuery.TryCompile("$['" + alternate + "']", out var query, out var error,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive), error);
        using var unique = JsonDocument.Parse("{\"" + name + "\":42}");
        Assert.True(query!.TrySelectFirst(unique.RootElement, out var value));
        Assert.Equal(42, value.GetInt32());
        using var ambiguous = JsonDocument.Parse("{\"" + name + "\":42,\"a" + name[1..] + "\":43}");
        Assert.False(query.TrySelectFirst(ambiguous.RootElement, out _));
    }

    /// <summary>缺失字段和大小写回退反复扫描同一消息时，不应逐属性构造名称字符串。</summary>
    [Theory]
    [InlineData("$.missing", false)]
    [InlineData("$.VALUE24", true)]
    public void PropertyMatching_BoundsRepeatedFallbackAllocations(string path, bool expected)
    {
        var json = "{" + string.Join(',', Enumerable.Range(1, 24).Select(static index => $"\"value{index}\":{index}")) + "}";
        using var document = JsonDocument.Parse(json);
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive), error);
        for (var index = 0; index < 256; index++)
            query!.TrySelectFirst(document.RootElement, out _);
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var found = false;
        JsonElement value = default;
        for (var index = 0; index < 10000; index++)
            found = query!.TrySelectFirst(document.RootElement, out value);
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        Assert.Equal(expected, found);
        if (expected) Assert.Equal(24, value.GetInt32());
        Assert.InRange(allocatedBytes, 0, 40000);
    }

    /// <summary>
    /// 验证字符串过滤器的单属性快速路径在启用忽略大小写时仍会回退到唯一属性匹配。
    /// </summary>
    [Fact]
    public void Filter_ShouldKeepUniqueCaseInsensitiveFallback()
    {
        using var document = JsonDocument.Parse("""
            { "items": [
              { "Measurement": "A", "v": 1 },
              { "Measurement": "B", "v": 2 }
            ] }
            """);
        Assert.True(JsonPathQuery.TryCompile(
            "$.items[?(@.measurement == 'B')].v",
            out var query,
            out var error,
            JsonPathQueryOptions.UniquePropertyNameCaseInsensitive), error);

        Assert.True(query!.TrySelectFirst(document.RootElement, out var value));
        Assert.Equal(2, value.GetInt32());
    }

    /// <summary>
    /// 验证过滤路径完成预编译和预热后，重复执行首匹配查询不产生托管堆分配。
    /// </summary>
    [Fact]
    public void SelectFirst_ShouldNotAllocateAfterFilterCompilation()
    {
        using var document = JsonDocument.Parse("""
            { "items": [
              { "m": "A", "v": 1 },
              { "m": "B", "v": 2 }
            ] }
            """);
        Assert.True(JsonPathQuery.TryCompile(
            "$.items[?(@.m == 'B')].v",
            out var query,
            out var error),
            error);

        for (var index = 0; index < 256; index++)
            query!.TrySelectFirst(document.RootElement, out _);

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var found = false;
        JsonElement value = default;
        for (var index = 0; index < 10_000; index++)
            found = query!.TrySelectFirst(document.RootElement, out value);
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        Assert.True(found);
        Assert.Equal(2, value.GetInt32());
        Assert.Equal(0, allocatedBytes);
    }

    /// <summary>
    /// 唯一查询跨越不匹配分支后仍保留目标节点，根节点及显式空值均属于有效匹配。
    /// </summary>
    [Theory]
    [InlineData("{\"v\":null}", "$", "{\"v\":null}")]
    [InlineData("{\"v\":null}", "$.v", "null")]
    [InlineData("{\"items\":[{}, {\"v\":null}]}", "$.items[*].v", "null")]
    [InlineData("{\"items\":[{}, {\"v\":7}]}", "$.items[0:2].v", "7")]
    [InlineData("{\"items\":[{\"v\":null}, {}]}", "$.items[1,0].v", "null")]
    [InlineData("{\"first\":1}", "$['missing','first']", "1")]
    [InlineData("{\"nested\":{\"v\":null}}", "$..v", "null")]
    [InlineData("{\"v\":null}", "$..*", "null")]
    [InlineData("[1]", "$..[0]", "1")]
    [InlineData("[1]", "$..[0:1]", "1")]
    [InlineData("{\"wanted\":true,\"items\":[{\"flag\":false,\"v\":1},{\"flag\":true,\"v\":2}]}", "$.items[?(@.flag == $.wanted)].v", "2")]
    public void SelectSingle_ShouldReturnOnlyCompleteMatch(string payload, string path, string expected)
    {
        using var document = JsonDocument.Parse(payload);
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error), error);

        Assert.True(query!.TrySelectSingle(document.RootElement, out var value));
        Assert.Equal(expected, value.GetRawText());
    }

    /// <summary>
    /// 每类分支选择器都按匹配次数识别歧义，相同值和重复联合选择也不能当作唯一匹配。
    /// </summary>
    [Theory]
    [InlineData("{\"items\":[{\"v\":7},{\"v\":7}]}", "$.items[*].v")]
    [InlineData("{\"a\":null,\"b\":null}", "$.*")]
    [InlineData("[1,2]", "$[0:2]")]
    [InlineData("[1,2]", "$[0,1]")]
    [InlineData("[1]", "$[0,0]")]
    [InlineData("{\"a\":1,\"b\":2}", "$['a','b']")]
    [InlineData("{\"a\":1}", "$['a','a']")]
    [InlineData("{\"items\":[{\"keep\":true,\"v\":null},{\"keep\":true,\"v\":null}]}", "$.items[?(@.keep == true)].v")]
    [InlineData("{\"v\":1,\"nested\":{\"v\":2}}", "$..v")]
    [InlineData("{\"v\":{\"nested\":2}}", "$..*")]
    [InlineData("[[1],[2]]", "$..[0]")]
    [InlineData("[1,2]", "$..[0:2]")]
    [InlineData("{\"a\":[{\"v\":1}],\"b\":[{}, {\"v\":2}]}", "$.*[*].v")]
    public void SelectSingle_ShouldRejectEveryMultipleMatchSelector(string payload, string path)
    {
        using var document = JsonDocument.Parse(payload);
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error), error);

        Assert.True(query!.TrySelectFirst(document.RootElement, out _));
        Assert.Throws<JsonException>(() => query.TrySelectSingle(document.RootElement, out _));
    }

    /// <summary>
    /// 候选节点存在但完整路径未命中时返回假值，不能将中途匹配误报为成功。
    /// </summary>
    [Theory]
    [InlineData("$.missing")]
    [InlineData("$.items[*].missing")]
    [InlineData("$.items[?(@.v == 3)].v")]
    [InlineData("$.items[4:9].v")]
    [InlineData("$..missing")]
    public void SelectSingle_ShouldReturnFalseForMissingPath(string path)
    {
        using var document = JsonDocument.Parse("{\"items\":[{\"v\":1},{\"v\":2}]}");
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error), error);

        Assert.False(query!.TrySelectSingle(document.RootElement, out var value));
        Assert.Equal(JsonValueKind.Undefined, value.ValueKind);
    }

    /// <summary>
    /// 预编译查询的匹配计数只属于单次调用，多次失败、首匹配及并发唯一查询互不污染。
    /// </summary>
    [Fact]
    public void SelectSingle_ShouldKeepSelectionStateLocalToEachCall()
    {
        using var single = JsonDocument.Parse("{\"items\":[{}, {\"v\":7}]}");
        using var multiple = JsonDocument.Parse("{\"items\":[{\"v\":1},{\"v\":2}]}");
        Assert.True(JsonPathQuery.TryCompile("$.items[*].v", out var query, out var error), error);

        Parallel.For(0, 256, index =>
        {
            Assert.Throws<JsonException>(() => query!.TrySelectSingle(multiple.RootElement, out _));
            Assert.True(query!.TrySelectSingle(single.RootElement, out var value));
            Assert.Equal(7, value.GetInt32());
            Assert.True(query.TrySelectFirst(multiple.RootElement, out value));
            Assert.Equal(1, value.GetInt32());
        });
    }

    /// <summary>
    /// 唯一匹配在完整过滤遍历及预热后同样不分配托管结果集合或查询状态对象。
    /// </summary>
    [Fact]
    public void SelectSingle_ShouldNotAllocateAfterFilterCompilation()
    {
        using var document = JsonDocument.Parse("{\"items\":[{\"m\":\"A\",\"v\":1},{\"m\":\"B\",\"v\":2}]}");
        Assert.True(JsonPathQuery.TryCompile("$.items[?(@.m == 'B')].v", out var query, out var error), error);
        for (var index = 0; index < 256; index++)
            query!.TrySelectSingle(document.RootElement, out _);

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var found = false;
        JsonElement value = default;
        for (var index = 0; index < 10_000; index++)
            found = query!.TrySelectSingle(document.RootElement, out value);
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        Assert.True(found);
        Assert.Equal(2, value.GetInt32());
        Assert.Equal(0, allocatedBytes);
    }

    /// <summary>
    /// 编译并执行查询，返回首个匹配节点的原始 JSON 文本。
    /// </summary>
    /// <param name="payload">JSON 负载。</param>
    /// <param name="path">JSONPath 表达式。</param>
    /// <returns>首个匹配节点的原始 JSON 文本。</returns>
    private static string SelectRaw(string payload, string path)
    {
        using var document = JsonDocument.Parse(payload);
        Assert.True(JsonPathQuery.TryCompile(path, out var query, out var error), error);
        Assert.True(query!.TrySelectFirst(document.RootElement, out var value));
        return value.GetRawText();
    }
}
