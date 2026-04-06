using Xunit;

namespace TUtility.Test.CommonTest;

public class MachineInfoTests
{
    #region GetCurrent

    [Fact]
    public void GetCurrent_ShouldReturnMachineInfo()
    {
        var info = MachineInfo.GetCurrent();
        Assert.NotNull(info);
    }

    [Fact]
    public void GetCurrent_ShouldHaveOSName()
    {
        var info = MachineInfo.GetCurrent();
        Assert.NotNull(info.OSName);
        Assert.NotEmpty(info.OSName);
    }

    [Fact]
    public void GetCurrent_ShouldHaveOSVersion()
    {
        var info = MachineInfo.GetCurrent();
        Assert.NotNull(info.OSVersion);
    }

    [Fact]
    public void GetCurrent_ShouldHaveMemory()
    {
        var info = MachineInfo.GetCurrent();
        Assert.True(info.Memory > 0);
    }

    [Fact]
    public void GetCurrent_ShouldHaveAvailableMemory()
    {
        var info = MachineInfo.GetCurrent();
        Assert.True(info.AvailableMemory > 0);
    }

    [Fact]
    public void GetCurrent_MemoryShouldBeGreaterOrEqualAvailable()
    {
        var info = MachineInfo.GetCurrent();
        Assert.True(info.Memory >= info.AvailableMemory);
    }

    #endregion

    #region Properties

    [Fact]
    public void OSName_ShouldBeSettable()
    {
        var info = new MachineInfo { OSName = "TestOS" };
        Assert.Equal("TestOS", info.OSName);
    }

    [Fact]
    public void OSVersion_ShouldBeSettable()
    {
        var info = new MachineInfo { OSVersion = "1.0.0" };
        Assert.Equal("1.0.0", info.OSVersion);
    }

    [Fact]
    public void Memory_ShouldBeSettable()
    {
        var info = new MachineInfo { Memory = 8192 };
        Assert.Equal(8192ul, info.Memory);
    }

    [Fact]
    public void CpuRate_ShouldBeSettable()
    {
        var info = new MachineInfo { CpuRate = 50.5 };
        Assert.Equal(50.5, info.CpuRate);
    }

    #endregion

    #region Multiple Calls

    [Fact]
    public void GetCurrent_MultipleCalls_ShouldReturnSameInstance()
    {
        var info1 = MachineInfo.GetCurrent();
        var info2 = MachineInfo.GetCurrent();
        Assert.Same(info1, info2);
    }

    #endregion
}
