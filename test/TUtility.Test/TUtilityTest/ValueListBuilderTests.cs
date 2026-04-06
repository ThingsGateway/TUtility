using System.Collections.Generic;
using Xunit;

namespace TUtility.Test.CommonTest;

public class ValueListBuilderTests
{
    #region Constructor

    [Fact]
    public void Constructor_Default_ShouldCreateEmptyBuilder()
    {
        var builder = new ValueListBuilder<int>();
        Assert.Equal(0, builder.AsSpan().Length);
        builder.Dispose();
    }

    [Fact]
    public void Constructor_WithCapacity_ShouldCreateEmptyBuilder()
    {
        var builder = new ValueListBuilder<int>(100);
        Assert.Equal(0, builder.AsSpan().Length);
        builder.Dispose();
    }

    [Fact]
    public void Constructor_WithSpan_ShouldUseProvidedBuffer()
    {
        Span<int> buffer = stackalloc int[64];
        var builder = new ValueListBuilder<int>(buffer);
        Assert.Equal(0, builder.AsSpan().Length);
        builder.Dispose();
    }

    #endregion

    #region Add

    [Fact]
    public void Add_SingleItem_ShouldIncreaseLength()
    {
        var builder = new ValueListBuilder<int>();
        builder.Add(42);
        Assert.Equal(1, builder.AsSpan().Length);
        builder.Dispose();
    }

    [Fact]
    public void Add_MultipleItems_ShouldIncreaseLength()
    {
        var builder = new ValueListBuilder<int>();
        for (int i = 0; i < 10; i++)
        {
            builder.Add(i);
        }
        Assert.Equal(10, builder.AsSpan().Length);
        builder.Dispose();
    }

    [Fact]
    public void Add_BeyondInitialCapacity_ShouldExpand()
    {
        Span<int> buffer = stackalloc int[4];
        var builder = new ValueListBuilder<int>(buffer);
        for (int i = 0; i < 100; i++)
        {
            builder.Add(i);
        }
        Assert.Equal(100, builder.AsSpan().Length);
        builder.Dispose();
    }

    #endregion

    #region AsSpan

    [Fact]
    public void AsSpan_ShouldReturnCorrectData()
    {
        var builder = new ValueListBuilder<int>();
        builder.Add(1);
        builder.Add(2);
        builder.Add(3);
        
        var span = builder.AsSpan();
        Assert.Equal(3, span.Length);
        Assert.Equal(1, span[0]);
        Assert.Equal(2, span[1]);
        Assert.Equal(3, span[2]);
        builder.Dispose();
    }

    [Fact]
    public void AsSpan_AfterMultipleAdds_ShouldReturnCorrectData()
    {
        var builder = new ValueListBuilder<int>();
        for (int i = 0; i < 50; i++)
        {
            builder.Add(i * 2);
        }
        
        var span = builder.AsSpan();
        Assert.Equal(50, span.Length);
        Assert.Equal(0, span[0]);
        Assert.Equal(98, span[49]);
        builder.Dispose();
    }

    #endregion

    #region Dispose

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        var builder = new ValueListBuilder<int>();
        builder.Add(1);
        builder.Dispose();
    }

    [Fact]
    public void Dispose_AfterUsingExternalSpan_ShouldNotThrow()
    {
        Span<int> buffer = stackalloc int[64];
        var builder = new ValueListBuilder<int>(buffer);
        builder.Add(1);
        builder.Dispose();
    }

    #endregion

    #region Reference Type

    [Fact]
    public void Add_ReferenceType_ShouldWork()
    {
        var builder = new ValueListBuilder<string>();
        builder.Add("hello");
        builder.Add("world");
        
        var span = builder.AsSpan();
        Assert.Equal(2, span.Length);
        Assert.Equal("hello", span[0]);
        Assert.Equal("world", span[1]);
        builder.Dispose();
    }

    #endregion

    #region Large Data

    [Fact]
    public void Add_LargeAmount_ShouldExpandCorrectly()
    {
        var builder = new ValueListBuilder<int>(4);
        for (int i = 0; i < 10000; i++)
        {
            builder.Add(i);
        }
        
        var span = builder.AsSpan();
        Assert.Equal(10000, span.Length);
        Assert.Equal(0, span[0]);
        Assert.Equal(9999, span[9999]);
        builder.Dispose();
    }

    #endregion
}
