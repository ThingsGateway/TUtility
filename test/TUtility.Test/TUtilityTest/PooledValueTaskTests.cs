using Xunit;

namespace TUtility.Test.CommonTest;

public class PooledValueTaskTests
{
    #region Basic Usage

    [Fact]
    public async Task PooledValueTask_Completed_ShouldReturnSuccessfully()
    {
        var task = CreateCompletedTask();
        await task;
    }

    private static async TUtility.PooledAwait.PooledValueTask CreateCompletedTask()
    {
        await Task.CompletedTask;
    }

    [Fact]
    public async Task PooledValueTask_WithValue_ShouldReturnValue()
    {
        var result = await CreateTaskWithValue(42);
        Assert.Equal(42, result);
    }

    private static async TUtility.PooledAwait.PooledValueTask<int> CreateTaskWithValue(int value)
    {
        await Task.CompletedTask;
        return value;
    }

    #endregion

    #region AsValueTask

    [Fact]
    public void AsValueTask_Default_ShouldReturnDefault()
    {
        var task = default(TUtility.PooledAwait.PooledValueTask);
        var valueTask = task.AsValueTask();
        Assert.Equal(default, valueTask);
    }

    [Fact]
    public async Task AsValueTask_Completed_ShouldConvert()
    {
        var task = CreateCompletedTask();
        var valueTask = task.AsValueTask();
        await valueTask;
    }

    #endregion

    #region Implicit Conversion

    [Fact]
    public async Task ImplicitConversion_ToValueTask_ShouldWork()
    {
        ValueTask task = CreateCompletedTask();
        await task;
    }

    #endregion

    #region Equals

    [Fact]
    public void Equals_SameInstance_ShouldReturnTrue()
    {
        var task = CreateCompletedTask();
        Assert.True(task.Equals(task));
    }

    [Fact]
    public void Equals_DefaultInstances_ShouldReturnTrue()
    {
        var task1 = default(TUtility.PooledAwait.PooledValueTask);
        var task2 = default(TUtility.PooledAwait.PooledValueTask);
        Assert.True(task1.Equals(task2));
    }

    #endregion

    #region GetHashCode

    [Fact]
    public void GetHashCode_Default_ShouldReturnZero()
    {
        var task = default(TUtility.PooledAwait.PooledValueTask);
        Assert.Equal(0, task.GetHashCode());
    }

    #endregion

    #region ToString

    [Fact]
    public void ToString_ShouldReturnTypeName()
    {
        var task = default(TUtility.PooledAwait.PooledValueTask);
        Assert.Equal("PooledValueTask", task.ToString());
    }

    #endregion

    #region Generic Version

    [Fact]
    public async Task PooledValueTaskT_Completed_ShouldReturnSuccessfully()
    {
        var result = await CreateTaskWithValue(100);
        Assert.Equal(100, result);
    }

    [Fact]
    public async Task PooledValueTaskT_Chained_ShouldWork()
    {
        var result = await ChainTasks(10);
        Assert.Equal(10, result);
    }

    private static async TUtility.PooledAwait.PooledValueTask<int> ChainTasks(int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            await Task.CompletedTask;
            total++;
        }
        return total;
    }

    #endregion
}
