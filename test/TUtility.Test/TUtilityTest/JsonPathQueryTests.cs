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
