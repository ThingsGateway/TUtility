using Xunit;

namespace TUtility.Test.CommonTest;

public class Crc32Tests
{
    #region Table

    [Fact]
    public void Table_ShouldHave256Entries()
    {
        Assert.Equal(256, Crc32.Table.Length);
    }

    [Fact]
    public void Table_ShouldBeInitialized()
    {
        Assert.NotEqual(0u, Crc32.Table[1]);
        Assert.NotEqual(0u, Crc32.Table[255]);
    }

    #endregion

    #region Update / Value

    [Fact]
    public void Update_EmptyData_ShouldReturnInitialValue()
    {
        var crc = new Crc32();
        crc.Update(Array.Empty<byte>());
        Assert.Equal(0x00000000u, crc.Value);
    }

    [Fact]
    public void Update_SimpleData_ShouldReturnCorrectCrc()
    {
        var crc = new Crc32();
        var data = "123456789"u8.ToArray();
        crc.Update(data);
        Assert.Equal(0xCBF43926u, crc.Value);
    }

    [Fact]
    public void Update_WithOffset_ShouldReturnCorrectCrc()
    {
        var crc = new Crc32();
        var data = "XX123456789XX"u8.ToArray();
        crc.Update(data, 2, 9);
        Assert.Equal(0xCBF43926u, crc.Value);
    }

    [Fact]
    public void Update_MultipleCalls_ShouldAccumulate()
    {
        var crc = new Crc32();
        crc.Update("1234"u8.ToArray());
        crc.Update("56789"u8.ToArray());
        Assert.Equal(0xCBF43926u, crc.Value);
    }

    #endregion

    #region Value

    [Fact]
    public void Value_AfterUpdate_ShouldReturnCorrectValue()
    {
        var crc = new Crc32();
        crc.Update("test"u8.ToArray());
        var value = crc.Value;
        Assert.NotEqual(0u, value);
    }

    [Fact]
    public void Value_BeforeUpdate_ShouldReturnInitial()
    {
        var crc = new Crc32();
        var value = crc.Value;
        Assert.Equal(0u, value);
    }

    #endregion

    #region Reset

    [Fact]
    public void Reset_ShouldClearValue()
    {
        var crc = new Crc32();
        crc.Update("test"u8.ToArray());
        crc.Reset();
        Assert.Equal(0u, crc.Value);
    }

    #endregion
}
