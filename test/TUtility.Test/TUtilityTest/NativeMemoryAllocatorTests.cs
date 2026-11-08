using System.Runtime.InteropServices;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证 Linux glibc 的空闲统计与归还，并确认其他平台不执行原生堆操作。</summary>
public sealed class NativeMemoryAllocatorTests
{
    /// <summary>保存真实平台快照和归还回执，便于复核分配量、空闲量与工作集口径。</summary>
    private readonly ITestOutputHelper _output;

    /// <summary>将原生实测证据写入当前测试的独立输出。</summary>
    public NativeMemoryAllocatorTests(ITestOutputHelper output) => _output = output;

    /// <summary>当前支持的平台必须返回真实分配器来源和自洽总量，其他平台保持缺测。</summary>
    [Fact]
    public void Snapshot_ShouldReportPlatformAllocatorOrUnsupported()
    {
        var snapshot = GlibcMemoryAllocator.ReadSnapshot();
        if (!OperatingSystem.IsLinux())
        {
            Assert.Equal(HealthReadStatus.Unsupported, snapshot.Status);
            Assert.Null(snapshot.TotalBytes);
            Assert.Null(snapshot.InUseBytes);
            Assert.Null(snapshot.FreeBytes);
            var result = GlibcMemoryAllocator.Trim();
            Assert.Equal(HealthReadStatus.Unsupported, result.Status);
            Assert.Null(result.PagesReleased);
            Assert.Null(result.AfterWorkingSetBytes);
            return;
        }
        Assert.Equal(HealthReadStatus.Ok, snapshot.Status);
        Assert.Equal("glibc mallinfo2", snapshot.Source);
        Assert.True(snapshot.TotalBytes > 0);
        Assert.Equal(snapshot.TotalBytes, snapshot.InUseBytes + snapshot.FreeBytes);
        Assert.Equal(snapshot.TotalBytes, snapshot.ArenaBytes + snapshot.MappedBytes);
    }

    /// <summary>触碰真实原生块后释放大部分，分配器应记录空闲；归还页不能破坏保留块的数据。</summary>
    [Fact]
    public void NativeTrim_ShouldPreserveLiveAllocations_AndReportRealSnapshots()
    {
        var initial = GlibcMemoryAllocator.ReadSnapshot();
        if (!OperatingSystem.IsLinux())
        {
            Assert.Equal(HealthReadStatus.Unsupported, initial.Status);
            return;
        }
        Assert.Equal(HealthReadStatus.Ok, initial.Status);
        var blocks = new List<IntPtr>();
        var buffer = new byte[16384];
        Array.Fill(buffer, (byte)0x5a);
        try
        {
            for (var index = 0; index < 2049; index++)
            {
                var pointer = Marshal.AllocHGlobal(buffer.Length);
                blocks.Add(pointer);
                Marshal.Copy(buffer, 0, pointer, buffer.Length);
            }
            var allocated = GlibcMemoryAllocator.ReadSnapshot();
            Assert.Equal(HealthReadStatus.Ok, allocated.Status);
            while (blocks.Count > 1)
            {
                Marshal.FreeHGlobal(blocks[0]);
                blocks.RemoveAt(0);
            }
            var freed = GlibcMemoryAllocator.ReadSnapshot();
            Assert.Equal(HealthReadStatus.Ok, freed.Status);
            Assert.True(allocated.InUseBytes - freed.InUseBytes > 16 * 1024 * 1024);
            var result = GlibcMemoryAllocator.Trim();
            _output.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { initial, allocated, freed, result }));
            Assert.Equal(HealthReadStatus.Ok, result.Status);
            Assert.NotNull(result.PagesReleased);
            Assert.True(result.BeforeWorkingSetBytes > 0);
            Assert.True(result.AfterWorkingSetBytes > 0);
            Assert.Equal(result.AfterAllocator.TotalBytes, result.AfterAllocator.InUseBytes + result.AfterAllocator.FreeBytes);
            Assert.Equal(0x5a, Marshal.ReadByte(blocks[0]));
            Assert.Equal(0x5a, Marshal.ReadByte(blocks[0], buffer.Length - 1));
        }
        finally
        {
            foreach (var pointer in blocks) Marshal.FreeHGlobal(pointer);
        }
    }
}
