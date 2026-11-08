using System.IO.MemoryMappedFiles;
using System.Text;

using TUtility;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证内核实测驻留口径、容器挂载解析和共享快照，不把虚拟保留量误算为物理内存。</summary>
public sealed class MemoryMonitorTests
{
    /// <summary>将真实内核采样保存在测试报告中，便于对照进程和控制组的统计范围。</summary>
    private readonly ITestOutputHelper _output;

    /// <summary>由测试运行器提供本例独立的诊断输出。</summary>
    public MemoryMonitorTests(ITestOutputHelper output) => _output = output;

    /// <summary>巨大的虚拟映射和零驻留必须分别保留，私有、共享分摊、栈与交换统计不能混算。</summary>
    [Fact]
    public void LinuxMappings_ShouldKeepVirtualSizeSeparateFromResidentAndPss()
    {
        using var reader = new StringReader("""
            10000000-90000000 r--p 00000000 00:01 1 /private/deployment/plugin.dll
            Size:            2097152 kB
            Rss:                  8 kB
            Pss:                  4 kB
            Private_Clean:        0 kB
            Private_Dirty:        0 kB
            Swap:                 0 kB
            90000000-90001000 rw-p 00000000 00:01 2 /private/deployment/large.dat
            Size:            1048576 kB
            Rss:                  0 kB
            Pss:                  0 kB
            Private_Dirty:        0 kB
            Swap:                 0 kB
            90001000-90002000 rwxp 00000000 00:00 0
            Size:                  4 kB
            Rss:                   4 kB
            Pss:                   4 kB
            Private_Dirty:         4 kB
            Swap:                  8 kB
            90002000-90003000 rw-p 00000000 00:00 0 [stack]
            Size:                  4 kB
            Rss:                   4 kB
            Pss:                   4 kB
            Private_Dirty:         4 kB
            Swap:                  0 kB
            """);
        var result = MachineInfo.ReadLinuxMappings(reader);
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.Equal(16 * 1024, result.ResidentBytes);
        Assert.Equal(12 * 1024, result.ProportionalBytes);
        Assert.Equal(8 * 1024, result.PrivateResidentBytes);
        Assert.Equal(4 * 1024, result.AnonymousExecutableBytes);
        Assert.Equal(4 * 1024, result.NamedStackBytes);
        Assert.Equal(8 * 1024, result.SwapBytes);
        var image = Assert.Single(result.Files, item => item.Name == "plugin.dll");
        Assert.Equal("Image", image.Kind);
        Assert.Equal(2L * 1024 * 1024 * 1024, image.VirtualBytes);
        var mapped = Assert.Single(result.Files, item => item.Name == "large.dat");
        Assert.Equal("MappedFile", mapped.Kind);
        Assert.Equal(0, mapped.ResidentBytes);
        Assert.Equal(1024L * 1024 * 1024, mapped.VirtualBytes);
        Assert.DoesNotContain(result.Files, item => item.Name.Contains('/'));
    }

    /// <summary>缺失驻留字段或非法单位时不发布伪正常总量，内核未提供 PSS 时仍保留有效 RSS。</summary>
    [Fact]
    public void LinuxMappings_ShouldRejectIncompleteResidentStatistics()
    {
        using var missingRss = new StringReader("1000-2000 rw-p 0000 00:00 0\nSize: 4 kB\nRss: 4 MB\n");
        Assert.Equal(HealthReadStatus.Failed, MachineInfo.ReadLinuxMappings(missingRss).Status);
        using var noPss = new StringReader("1000-2000 rw-p 0000 00:00 0\nSize: 4 kB\nRss: 4 kB\n");
        var result = MachineInfo.ReadLinuxMappings(noPss);
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.Null(result.ProportionalBytes);
        Assert.Equal(4096, result.ResidentBytes);
    }

    /// <summary>同一文件存在缺测分段时，后续有效分段不能把部分 PSS 或虚拟长度伪装成完整值。</summary>
    [Fact]
    public void LinuxMappings_ShouldKeepPartialFileMetricsUnavailable()
    {
        using var reader = new StringReader("""
            1000-2000 r--p 0000 00:01 1 /app/plugin.dll
            Rss: 4 kB
            2000-3000 r--p 1000 00:01 1 /app/plugin.dll
            Size: 4 kB
            Rss: 4 kB
            Pss: 2 kB
            """);
        var result = MachineInfo.ReadLinuxMappings(reader);
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.Equal(8192, result.ResidentBytes);
        Assert.Null(result.ProportionalBytes);
        var file = Assert.Single(result.Files);
        Assert.Null(file.ProportionalBytes);
        Assert.Null(file.VirtualBytes);
    }

    /// <summary>运行时双映射使用内存文件，RSS 会计入两个别名，PSS 分摊物理页且不误归类为 DLL。</summary>
    [Fact]
    public void LinuxMappings_ShouldRecognizeExecutableMemoryFilesAndTheirAliases()
    {
        using var reader = new StringReader("""
            1000-2000 rw-s 0000 00:01 1 /memfd:doublemapper (deleted)
            Size: 4 kB
            Rss: 4 kB
            Pss: 2 kB
            2000-3000 r-xs 0000 00:01 1 /memfd:doublemapper (deleted)
            Size: 4 kB
            Rss: 4 kB
            Pss: 2 kB
            """);
        var result = MachineInfo.ReadLinuxMappings(reader);
        Assert.Equal(8192, result.ResidentBytes);
        Assert.Equal(4096, result.ProportionalBytes);
        Assert.Equal(4096, result.MemoryFileExecutableBytes);
        Assert.Equal(0, result.AnonymousExecutableBytes);
        var file = Assert.Single(result.Files);
        Assert.Equal("MemoryFile", file.Kind);
        Assert.Equal("memfd:doublemapper", file.Name);
        Assert.Equal(4096, file.ProportionalBytes);
    }

    /// <summary>文件名跨八千一百九十二字符分块且末行无换行时仍完整统计，流式读取不能裁掉带空格的文件名。</summary>
    [Fact]
    public void LinuxMappings_ShouldKeepFileNamesAcrossReadBoundaries()
    {
        var text = new string('\n', 8140) + "1000-2000 r--p 0000 00:01 1 /app/mapped file.dat\r\nSize: 4 kB\r\nRss: 4 kB\r\nPss: 2 kB\r\nPrivate_Dirty: 4 kB";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        using var reader = new StreamReader(stream, Encoding.UTF8, false, 128);
        var result = MachineInfo.ReadLinuxMappings(reader);
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        var file = Assert.Single(result.Files);
        Assert.Equal("mapped file.dat", file.Name);
        Assert.Equal(4096, file.ResidentBytes);
        Assert.Equal(4096, file.PrivateResidentBytes);
        Assert.Equal(2048, file.ProportionalBytes);
    }

    /// <summary>超长行或过多文件分组均有界退出，明细裁剪不能影响完整类别统计。</summary>
    [Fact]
    public void LinuxMappings_ShouldBoundInputAndFileGroups()
    {
        using var oversized = new StringReader(new string('x', 8193));
        var failed = MachineInfo.ReadLinuxMappings(oversized);
        Assert.Equal(HealthReadStatus.Failed, failed.Status);
        Assert.True(failed.Truncated);
        Assert.Null(failed.ResidentBytes);
        var text = new StringBuilder();
        for (var index = 0; index < 4200; index++)
            text.Append($"{0x10000000 + index * 4096:x}-{0x10001000 + index * 4096:x} r--p 0000 00:01 1 /app/{index}.dat\nRss: {(index == 4095 ? 128 : 4)} kB\nPss: 2 kB\n");
        using var reader = new StringReader(text.ToString());
        var result = MachineInfo.ReadLinuxMappings(reader);
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.True(result.Truncated);
        Assert.Equal(4096, result.FileCount);
        Assert.Equal(32, result.Files.Length);
        Assert.Equal(4200L * 4096 + 124 * 1024, result.ResidentBytes);
        Assert.Equal(result.ResidentBytes, Assert.Single(result.Categories).ResidentBytes);
        Assert.Equal("4095.dat", result.Files[0].Name);
        Assert.Equal(Enumerable.Range(0, 31).Select(index => $"{index}.dat"), result.Files.Skip(1).Select(file => file.Name));
    }

    /// <summary>固定四千段只物化有界文件名和最终快照，防止逐行字符串与逐段 DTO 分配回归。</summary>
    [Fact]
    public void LinuxMappings_ShouldAvoidPerLineAllocations()
    {
        var text = new StringBuilder();
        for (var index = 0; index < 4096; index++)
        {
            text.Append($"{0x10000000 + index * 4096:x}-{0x10001000 + index * 4096:x} r--p 0000 00:01 1 /app/{index % 64}.dll\n");
            text.Append("Size: 4 kB\nRss: 4 kB\nPss: 2 kB\nPrivate_Clean: 0 kB\nPrivate_Dirty: 4 kB\nSwap: 0 kB\nReferenced: 4 kB\nVmFlags: rd mr mw me sd\n");
        }
        var input = text.ToString();
        using (var warmup = new StringReader(input)) MachineInfo.ReadLinuxMappings(warmup);
        using var reader = new StringReader(input);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var result = MachineInfo.ReadLinuxMappings(reader);
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.Equal(4096L * 4096, result.ResidentBytes);
        Assert.True(allocated < 512 * 1024, $"Mapping parser allocated {allocated} bytes.");
    }

    /// <summary>反复查询真实 Windows 页表不能重建托管大数组，诊断完成后仍保留有效物理驻留分类。</summary>
    [Fact]
    public void WindowsMappings_ShouldAvoidWorkingSetArraysOnManagedHeap()
    {
        if (!OperatingSystem.IsWindows()) return;
        MachineInfo.ReadWindowsMappings();
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        var result = MachineInfo.ReadWindowsMappings();
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.Equal(HealthReadStatus.Ok, result.Status);
        Assert.True(result.ResidentBytes > 0);
        Assert.True(allocated < 512 * 1024, $"Working-set reader allocated {allocated} managed bytes.");
    }

    /// <summary>控制器实际挂载根可以是宿主子目录或容器命名空间根，v1 与 v2 均按内核当前布局定位。</summary>
    [Theory]
    [InlineData("0::/docker/abc", "1 0 0:1 /docker /sys/fs/cgroup rw - cgroup2 cgroup rw", "/sys/fs/cgroup/abc", "v2")]
    [InlineData("0::/", "1 0 0:1 /docker/abc /sys/fs/cgroup rw - cgroup2 cgroup rw", "/sys/fs/cgroup", "v2")]
    [InlineData("4:memory:/docker/abc", "1 0 0:1 / /sys/fs/cgroup/memory rw - cgroup cgroup rw,memory", "/sys/fs/cgroup/memory/docker/abc", "v1")]
    public void Cgroup_ShouldResolveActualMountRoot(string membership, string mount, string directory, string version)
    {
        var result = MachineInfo.ResolveController([membership], [mount]);
        Assert.NotNull(result);
        Assert.Equal(directory.Replace('/', Path.DirectorySeparatorChar), result.Value.Directory.Replace('/', Path.DirectorySeparatorChar));
        Assert.Equal(version, result.Value.Version);
    }

    /// <summary>单客户端与并发客户端共用同一快照，查询不要求执行 GC 或启用管理员权限。</summary>
    [Fact]
    public async Task Snapshot_ShouldShareRealProcessMappingsAndReadTouchedFilePages()
    {
        var path = Path.Combine(Path.GetTempPath(), $"memory-monitor-{Guid.NewGuid():N}.dat");
        try
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite);
            file.SetLength(16 * 1024 * 1024);
            using var mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, true);
            using var view = mapping.CreateViewAccessor();
            for (long offset = 0; offset < file.Length; offset += Environment.SystemPageSize) view.Write(offset, (byte)37);
            using var service = new MachineInfo();
            var result = service.GetMemorySnapshot();
            _output.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));
            Assert.Equal(Environment.ProcessId, result.ProcessId);
            Assert.Equal(OperatingSystem.IsLinux() ? HealthReadStatus.Ok : HealthReadStatus.Unsupported, result.Allocator.Status);
            Assert.Equal(HealthReadStatus.Ok, result.Mappings.Status);
            Assert.True(result.Mappings.ResidentBytes > 0);
            var resident = Assert.Single(result.Mappings.Files, item => item.Name == Path.GetFileName(path));
            Assert.Equal("MappedFile", resident.Kind);
            Assert.True(resident.ResidentBytes >= 8 * 1024 * 1024);
            Assert.Contains(result.Mappings.Files, item => item.Kind == "Image");
            Assert.Equal(result.Mappings.ResidentBytes, result.Mappings.Categories.Sum(item => item.ResidentBytes));
            var snapshots = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(service.GetMemorySnapshot)));
            Assert.All(snapshots, snapshot => Assert.Same(result, snapshot));
        }
        finally { File.Delete(path); }
    }
}
