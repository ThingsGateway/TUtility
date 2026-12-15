using System.Runtime.CompilerServices;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>覆盖容器预算和处理器计数的边界，防止资源整理引入虚假可用量与重复计费。</summary>
[Collection("Process execution")]
public sealed class MachineResourceTests
{
    /// <summary>控制组零使用仍受限额约束，超限与主机压力均不能造成无符号下溢。</summary>
    [Theory]
    [InlineData(1024L, 800L, 512L, 0L, 512UL, 512UL)]
    [InlineData(1024L, 800L, 512L, 600L, 512UL, 0UL)]
    [InlineData(1024L, 100L, 512L, 200L, 512UL, 100UL)]
    [InlineData(1024L, 1200L, null, null, 1024UL, 1024UL)]
    [InlineData(1024L, 800L, null, 100L, 1024UL, 800UL)]
    public void EffectiveMemory_ShouldRespectHostAndCgroup(long total, long available, long? limit, long? usage, ulong expectedTotal, ulong expectedAvailable)
    {
        Assert.Equal((expectedTotal, expectedAvailable), MachineInfo.GetEffectiveMemory(total, available, limit, usage));
    }

    /// <summary>统计等待时间和被窃取时间，但忽略已包含于用户时间的访客字段。</summary>
    [Fact]
    public void CpuTime_ShouldIgnoreGuestAndIncludeIoWaitAndSteal()
    {
        Assert.Equal((360L, 90L), MachineInfo.ParseCpuTime("cpu  10 20 30 40 50 60 70 80 1000 2000"));
        Assert.Null(MachineInfo.ParseCpuTime("cpu 1 2 invalid 4"));
        Assert.Null(MachineInfo.ParseCpuTime("cpu 9223372036854775807 1 0 0"));
    }

    /// <summary>旧实例退场后并发读取只重建一次。重复释放旧实例不能撤下新身份。</summary>
    [Fact]
    public async Task Current_ShouldPublishOneInitializedInstance()
    {
        var previous = MachineInfo.GetCurrent();
        previous.Dispose();
        var values = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(MachineInfo.GetCurrent)));
        var current = values[0];
        Assert.NotSame(previous, current);
        previous.Dispose();
        Assert.Same(current, MachineInfo.GetCurrent());
        Assert.All(values, value => Assert.Same(current, value));
        Assert.False(string.IsNullOrWhiteSpace(current.OSName));
        Assert.False(string.IsNullOrWhiteSpace(current.UUID));
        Assert.True(current.Memory > 0);
    }

    /// <summary>显式刷新更新同一个共享快照，资源属性与接口容量保持相同单位和上下界。</summary>
    [Fact]
    public void Refresh_ShouldPublishOneConsistentSnapshot()
    {
        using var machine = new MachineInfo();
        var first = machine.GetRuntimeSnapshot();
        machine.Refresh();
        var next = machine.GetRuntimeSnapshot();
        Assert.NotSame(first, next);
        Assert.Equal(machine.Memory, next.SystemInfo.MemoryTotal);
        Assert.Equal(machine.Memory - machine.AvailableMemory, next.SystemInfo.MemoryUsed);
        Assert.InRange(next.SystemInfo.MemoryPercent, 0, 100);
        Assert.InRange(machine.CpuRate, 0, 1);
        Assert.InRange(machine.ProcessCpuRate, 0, 1);
    }

    /// <summary>实例释放后所有采样入口停止接收工作，不能重新创建缓存或原生查询。</summary>
    [Fact]
    public void DisposedMachine_ShouldRejectEverySamplingEntry()
    {
        var machine = new MachineInfo();
        machine.Dispose();
        machine.Dispose();
        Assert.Throws<OperationCanceledException>(() => machine.GetRuntimeSnapshot());
        Assert.Throws<OperationCanceledException>(() => machine.GetMemorySnapshot());
        Assert.Throws<OperationCanceledException>(() => { _ = machine.GetHealthSnapshotAsync(); });
        Assert.Throws<OperationCanceledException>(machine.Refresh);
        Assert.Throws<OperationCanceledException>(machine.RefreshSpeed);
    }

    /// <summary>已释放实例即使仍被宿主引用，也不能继续保留运行时和内存诊断快照。</summary>
    [Fact]
    public void DisposedMachine_ShouldReleaseCachedSnapshots()
    {
        var (machine, runtime, memory) = CreateDisposedMachine();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(runtime.IsAlive);
        Assert.False(memory.IsAlive);
        GC.KeepAlive(machine);
    }

    /// <summary>在独立栈帧创建弱引用，避免测试局部变量的生存期干扰释放验证。</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (MachineInfo Machine, WeakReference Runtime, WeakReference Memory) CreateDisposedMachine()
    {
        var machine = new MachineInfo();
        var runtime = new WeakReference(machine.GetRuntimeSnapshot());
        var memory = new WeakReference(machine.GetMemorySnapshot());
        machine.Dispose();
        return (machine, runtime, memory);
    }

    /// <summary>手动回收属于进程级操作，不同采样实例也必须共享冷却与互斥边界。</summary>
    [Fact]
    public void ManualCollection_ShouldShareCooldownAcrossInstances()
    {
        using var first = new MachineInfo();
        using var second = new MachineInfo();
        first.CollectGarbage(new CollectGarbageInput { Generation = 0 });
        Assert.Throws<InvalidOperationException>(() => second.CollectGarbage(new CollectGarbageInput { Generation = 0 }));
    }
}
