using Xunit;

namespace TUtility.Test.CommonTest;

public class ObjectPoolTests
{
    #region Constructor

    [Fact]
    public void Constructor_ShouldInitializeWithName()
    {
        var pool = new ObjectPool<TestObject>();
        Assert.Contains("TestObject", pool.Name);
    }

    [Fact]
    public void Constructor_WithGcClear_ShouldInitialize()
    {
        var pool = new ObjectPool<TestObject>(useGcClear: true);
        Assert.NotNull(pool);
    }

    #endregion

    #region TryGet

    [Fact]
    public void TryGet_EmptyPool_ShouldReturnNull()
    {
        var pool = new ObjectPool<TestObject>();
        var result = pool.TryGet();
        Assert.Null(result);
    }

    [Fact]
    public void TryGet_AfterPut_ShouldReturnSameObject()
    {
        var pool = new ObjectPool<TestObject>();
        var obj = new TestObject { Value = 42 };
        
        pool.TryPut(obj);
        var result = pool.TryGet();
        
        Assert.Same(obj, result);
        Assert.Equal(42, result!.Value);
    }

    [Fact]
    public void TryGet_MultipleObjects_ShouldReturnInLifoOrder()
    {
        var pool = new ObjectPool<TestObject>();
        var obj1 = new TestObject { Value = 1 };
        var obj2 = new TestObject { Value = 2 };
        
        pool.TryPut(obj1);
        pool.TryPut(obj2);
        
        var result1 = pool.TryGet();
        var result2 = pool.TryGet();
        
        Assert.Equal(2, result1!.Value);
        Assert.Equal(1, result2!.Value);
    }

    #endregion

    #region TryPut

    [Fact]
    public void TryPut_Null_ShouldReturnFalse()
    {
        var pool = new ObjectPool<TestObject>();
        var result = pool.TryPut(null!);
        Assert.False(result);
    }

    [Fact]
    public void TryPut_ValidObject_ShouldReturnTrue()
    {
        var pool = new ObjectPool<TestObject>();
        var obj = new TestObject();
        var result = pool.TryPut(obj);
        Assert.True(result);
    }

    [Fact]
    public void TryPut_ShouldIncreaseFreeCount()
    {
        var pool = new ObjectPool<TestObject>();
        Assert.Equal(0, pool.FreeCount);
        
        pool.TryPut(new TestObject());
        Assert.Equal(1, pool.FreeCount);
        
        pool.TryPut(new TestObject());
        Assert.Equal(2, pool.FreeCount);
    }

    #endregion

    #region FreeCount

    [Fact]
    public void FreeCount_AfterGet_ShouldDecrease()
    {
        var pool = new ObjectPool<TestObject>();
        pool.TryPut(new TestObject());
        pool.TryPut(new TestObject());
        
        Assert.Equal(2, pool.FreeCount);
        
        pool.TryGet();
        Assert.Equal(1, pool.FreeCount);
    }

    #endregion

    #region Clear

    [Fact]
    public void Clear_ShouldRemoveAllObjects()
    {
        var pool = new ObjectPool<TestObject>();
        pool.TryPut(new TestObject());
        pool.TryPut(new TestObject());
        
        Assert.Equal(2, pool.FreeCount);
        
        pool.Clear();
        Assert.Equal(0, pool.FreeCount);
    }

    [Fact]
    public void Clear_AfterClear_TryGetShouldReturnNull()
    {
        var pool = new ObjectPool<TestObject>();
        pool.TryPut(new TestObject());
        pool.Clear();
        
        var result = pool.TryGet();
        Assert.Null(result);
    }

    #endregion

    private class TestObject
    {
        public int Value { get; set; }
    }
}
