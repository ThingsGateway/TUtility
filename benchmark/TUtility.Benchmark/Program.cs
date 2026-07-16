using BenchmarkDotNet.Running;

namespace TUtility.Benchmark;

/// <summary>
/// 提供队列基准测试的命令行入口，并将筛选参数交给 BenchmarkDotNet。
/// </summary>
internal static class Program
{
    /// <summary>
    /// 运行当前程序集内选中的基准测试。
    /// </summary>
    /// <param name="args">BenchmarkDotNet 命令行参数。</param>
    static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
