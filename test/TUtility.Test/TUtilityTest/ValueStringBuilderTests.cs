using System.Text;

using Xunit;

namespace TUtility.Test.CommonTest;

public class ValueStringBuilderTests
{
    #region Constructor

    [Fact]
    public void Constructor_Default_ShouldCreateEmptyBuilder()
    {
        var vsb = new ValueStringBuilder();
        Assert.Equal(0, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Constructor_WithCapacity_ShouldCreateEmptyBuilder()
    {
        var vsb = new ValueStringBuilder(256);
        Assert.Equal(0, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Constructor_WithSpan_ShouldUseProvidedBuffer()
    {
        Span<char> buffer = stackalloc char[64];
        var vsb = new ValueStringBuilder(buffer);
        Assert.Equal(0, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Constructor_WithString_ShouldInitializeWithContent()
    {
        var vsb = new ValueStringBuilder("hello");
        Assert.Equal(5, vsb.Length);
        vsb.Dispose();
    }

    #endregion

    #region Append

    [Fact]
    public void Append_String_ShouldIncreaseLength()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello");
        Assert.Equal(5, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Append_MultipleAppends_ShouldConcatenate()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello");
        vsb.Append(" ");
        vsb.Append("world");
        Assert.Equal(11, vsb.Length);
        Assert.Equal("hello world", vsb.ToString());
    }

    [Fact]
    public void Append_Char_ShouldIncreaseLength()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append('a');
        vsb.Append('b');
        vsb.Append('c');
        Assert.Equal(3, vsb.Length);
        Assert.Equal("abc", vsb.ToString());
    }

    [Fact]
    public void Append_EmptyString_ShouldNotChangeLength()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello");
        var lenBefore = vsb.Length;
        vsb.Append("");
        Assert.Equal(lenBefore, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Append_CharMultipleTimes_ShouldIncreaseLength()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append('x', 5);
        Assert.Equal(5, vsb.Length);
        Assert.Equal("xxxxx", vsb.ToString());
    }

    #endregion

    #region ToString

    [Fact]
    public void ToString_Empty_ShouldReturnEmpty()
    {
        var vsb = new ValueStringBuilder();
        Assert.Equal("", vsb.ToString());
    }

    [Fact]
    public void ToString_WithContent_ShouldReturnCorrectString()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("test");
        Assert.Equal("test", vsb.ToString());
    }

    #endregion

    #region Length

    [Fact]
    public void Length_AfterAppend_ShouldReturnCorrectValue()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello");
        Assert.Equal(5, vsb.Length);
        vsb.Dispose();
    }

    [Fact]
    public void Length_CanBeSet()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello world");
        vsb.Length = 5;
        Assert.Equal(5, vsb.Length);
        Assert.Equal("hello", vsb.ToString());
    }

    #endregion

    #region Dispose

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("test");
        vsb.Dispose();
    }

    #endregion

    #region Large Content

    [Fact]
    public void Append_LargeContent_ShouldExpand()
    {
        var vsb = new ValueStringBuilder(16);
        for (int i = 0; i < 100; i++)
        {
            vsb.Append('x');
        }
        Assert.Equal(100, vsb.Length);
        vsb.Dispose();
    }

    #endregion

    #region Clear

    [Fact]
    public void Clear_ShouldResetLength()
    {
        var vsb = new ValueStringBuilder();
        vsb.Append("hello");
        vsb.Clear();
        Assert.Equal(0, vsb.Length);
        vsb.Dispose();
    }

    #endregion

    #region AppendLine

    [Fact]
    public void AppendLine_ShouldAddNewLine()
    {
        var vsb = new ValueStringBuilder();
        vsb.AppendLine("hello");
        Assert.Equal("hello" + Environment.NewLine, vsb.ToString());
    }

    [Fact]
    public void AppendLine_Empty_ShouldAddNewLineOnly()
    {
        var vsb = new ValueStringBuilder();
        vsb.AppendLine();
        Assert.Equal(Environment.NewLine, vsb.ToString());
        vsb.Dispose();
    }

    #endregion

    #region Capacity

    [Fact]
    public void Capacity_ShouldBeAtLeastInitialCapacity()
    {
        var vsb = new ValueStringBuilder(100);
        Assert.True(vsb.Capacity >= 100);
        vsb.Dispose();
    }

    #endregion
}
