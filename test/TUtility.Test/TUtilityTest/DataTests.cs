using Xunit;

namespace TUtility.Test.CommonTest;

public class DataTests
{
    #region BasePageInput

    [Fact]
    public void BasePageInput_Default_ShouldHaveDefaultValues()
    {
        var input = new BasePageInput();
        Assert.Equal(1, input.Current);
        Assert.Equal(10, input.Size);
    }

    [Fact]
    public void BasePageInput_CanSetValues()
    {
        var input = new BasePageInput
        {
            Current = 2,
            Size = 50
        };
        Assert.Equal(2, input.Current);
        Assert.Equal(50, input.Size);
    }

    [Fact]
    public void BasePageInput_SortField_ShouldBeInitialized()
    {
        var input = new BasePageInput();
        Assert.NotNull(input.SortField);
        Assert.Empty(input.SortField);
    }

    #endregion

    #region IBasePageInput

    [Fact]
    public void IBasePageInput_AsInterface_ShouldWork()
    {
        IBasePageInput input = new BasePageInput();
        Assert.Equal(1, input.Current);
        Assert.Equal(10, input.Size);
    }

    #endregion
}
