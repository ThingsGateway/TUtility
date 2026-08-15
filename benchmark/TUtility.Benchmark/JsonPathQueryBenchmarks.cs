using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

using System.Text.Json;

using TUtility.Json.Extension;

namespace TUtility.Benchmark;

/// <summary>
/// 对比固定下标、预编译过滤与等价手写遍历的 JSONPath 首匹配开销。
/// </summary>
[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
public class JsonPathQueryBenchmarks
{
    /// <summary>
    /// 过滤条件中的目标测点名称。
    /// </summary>
    private const string TargetMeasurement = "ZP_AA01_01_VC";

    /// <summary>
    /// 固定下标查询，作为 JSONPath 路径调度基线。
    /// </summary>
    private JsonPathQuery _directQuery = null!;

    /// <summary>
    /// 字符串等值过滤查询，覆盖 MQTT 的主要使用方式。
    /// </summary>
    private JsonPathQuery _filterQuery = null!;

    /// <summary>
    /// 基准期间保持存活的 JSON 文档。
    /// </summary>
    private JsonDocument _document = null!;

    /// <summary>
    /// 初始化稳定负载并在计时前完成 JSONPath 编译。
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        _document = JsonDocument.Parse("""
            { "devs": [{ "d": [
              { "m": "ZP_AA01_01_F", "v": 4996 },
              { "m": "ZP_AA01_01_VA", "v": 2333 },
              { "m": "ZP_AA01_01_VB", "v": 2333 },
              { "m": "ZP_AA01_01_VC", "v": 233.4 }
            ] }] }
            """);
        JsonPathQuery.TryCompile("$.devs[0].d[3].v", out _directQuery, out _);
        JsonPathQuery.TryCompile(
            "$.devs[0].d[?(@.m == 'ZP_AA01_01_VC')].v",
            out _filterQuery,
            out _);
    }

    /// <summary>
    /// 释放基准持有的 JSON 文档。
    /// </summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        _document.Dispose();
    }

    /// <summary>
    /// 执行固定数组下标的预编译查询。
    /// </summary>
    /// <returns>目标数值。</returns>
    [Benchmark(Baseline = true)]
    public double DirectIndex()
    {
        _directQuery.TrySelectFirst(_document.RootElement, out var value);
        return value.GetDouble();
    }

    /// <summary>
    /// 执行字符串等值条件的预编译过滤查询。
    /// </summary>
    /// <returns>目标数值。</returns>
    [Benchmark]
    public double FilterStringEquality()
    {
        _filterQuery.TrySelectFirst(_document.RootElement, out var value);
        return value.GetDouble();
    }

    /// <summary>
    /// 使用 System.Text.Json 原语执行等价遍历，量化通用查询调度之外的优化空间。
    /// </summary>
    /// <returns>目标数值。</returns>
    [Benchmark]
    public double ManualStringEquality()
    {
        var values = _document.RootElement.GetProperty("devs")[0].GetProperty("d");
        foreach (var item in values.EnumerateArray())
        {
            if (item.GetProperty("m").ValueEquals(TargetMeasurement))
                return item.GetProperty("v").GetDouble();
        }

        return double.NaN;
    }

    /// <summary>
    /// 使用编译期 UTF-8 常量执行等价遍历，给预编码查询提供接近硬编码上限的参照。
    /// </summary>
    /// <returns>目标数值。</returns>
    [Benchmark]
    public double ManualUtf8StringEquality()
    {
        var values = _document.RootElement.GetProperty("devs"u8)[0].GetProperty("d"u8);
        foreach (var item in values.EnumerateArray())
        {
            if (item.GetProperty("m"u8).ValueEquals("ZP_AA01_01_VC"u8))
                return item.GetProperty("v"u8).GetDouble();
        }

        return double.NaN;
    }
}
