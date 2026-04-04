using Xunit;

namespace TUtility.Test.CommonTest;

public class LinqHelperTests
{

    #region ForEachAsync

    [Fact]
    public async Task ForEachAsync_ShouldExecuteAsyncActionOnEachItem()
    {
        var list = new List<int> { 1, 2, 3 };
        var result = new List<int>();

        await list.ForEachAsync(async x =>
        {
            await Task.Yield();
            result.Add(x * 2);
        });

        Assert.Equal([2, 4, 6], result);
    }

    #endregion

    #region WhereIF

    [Fact]
    public void WhereIF_WhenTrue_ShouldFilter()
    {
        var list = new List<int> { 1, 2, 3, 4, 5 };
        var result = list.WhereIF(true, x => x > 3).ToList();
        Assert.Equal([4, 5], result);
    }

    [Fact]
    public void WhereIF_WhenFalse_ShouldReturnAll()
    {
        var list = new List<int> { 1, 2, 3, 4, 5 };
        var result = list.WhereIF(false, x => x > 3).ToList();
        Assert.Equal(5, result.Count);
    }

    #endregion

    #region WhereIf

    [Fact]
    public void WhereIf_WhenTrue_ShouldFilter()
    {
        var list = new List<int> { 1, 2, 3, 4, 5 };
        var result = list.WhereIf(true, x => x <= 2).ToList();
        Assert.Equal([1, 2], result);
    }

    [Fact]
    public void WhereIf_WhenFalse_ShouldReturnAll()
    {
        var list = new List<int> { 1, 2, 3, 4, 5 };
        var result = list.WhereIf(false, x => x <= 2).ToList();
        Assert.Equal(5, result.Count);
    }

    #endregion

    #region Batch

    [Fact]
    public void Batch_ShouldSplitIntoCorrectSizedBatches()
    {
        var source = Enumerable.Range(1, 10);
        var batches = source.Batch(3).ToList();

        Assert.Equal(4, batches.Count);
        Assert.Equal([1, 2, 3], batches[0]);
        Assert.Equal([4, 5, 6], batches[1]);
        Assert.Equal([7, 8, 9], batches[2]);
        Assert.Equal([10], batches[3]);
    }

    [Fact]
    public void Batch_ExactMultiple_ShouldNotHavePartialBatch()
    {
        var source = Enumerable.Range(1, 9);
        var batches = source.Batch(3).ToList();
        Assert.Equal(3, batches.Count);
        Assert.All(batches, b => Assert.Equal(3, b.Count));
    }

    [Fact]
    public void Batch_EmptySource_ShouldReturnEmpty()
    {
        var source = Enumerable.Empty<int>();
        var batches = source.Batch(5).ToList();
        Assert.Empty(batches);
    }

    [Fact]
    public void Batch_NegativeSize_ShouldThrow()
    {
        var source = Enumerable.Range(1, 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Batch(-1).ToList());
    }

    [Fact]
    public void Batch_ZeroSize_ShouldThrow()
    {
        var source = Enumerable.Range(1, 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Batch(0).ToList());
    }

    [Fact]
    public void Batch_BatchSizeLargerThanSource_ShouldReturnSingleBatch()
    {
        var source = Enumerable.Range(1, 3);
        var batches = source.Batch(100).ToList();
        Assert.Single(batches);
        Assert.Equal(3, batches[0].Count);
    }

    [Fact]
    public void Batch_NullSource_ShouldThrow()
    {
        IEnumerable<int> source = null!;
        Assert.Throws<ArgumentNullException>(() => source.Batch(5).ToList());
    }

    #endregion

    #region AddIF

    [Fact]
    public void AddIF_WhenTrue_ShouldAddItem()
    {
        ICollection<int> list = new List<int> { 1, 2 };
        list.AddIF(true, () => 3);
        Assert.Equal(3, list.Count);
        Assert.Contains(3, list);
    }

    [Fact]
    public void AddIF_WhenFalse_ShouldNotAddItem()
    {
        ICollection<int> list = new List<int> { 1, 2 };
        list.AddIF(false, () => 3);
        Assert.Equal(2, list.Count);
    }

    #endregion

    #region RemoveWhere

    [Fact]
    public void RemoveWhere_ShouldRemoveMatchingItems()
    {
        ICollection<int> list = new List<int> { 1, 2, 3, 4, 5 };
        list.RemoveWhere(x => x > 3);
        Assert.Equal(3, list.Count);
        Assert.DoesNotContain(4, list);
        Assert.DoesNotContain(5, list);
    }

    [Fact]
    public void RemoveWhere_NoMatch_ShouldNotRemoveAnything()
    {
        ICollection<int> list = new List<int> { 1, 2, 3 };
        list.RemoveWhere(x => x > 10);
        Assert.Equal(3, list.Count);
    }

    #endregion

    #region AddRange (Dictionary)

    [Fact]
    public void AddRange_Dictionary_ShouldAddAllEntries()
    {
        var dict = new Dictionary<string, int> { { "a", 1 } };
        var toAdd = new Dictionary<string, int> { { "b", 2 }, { "c", 3 } };

        dict.AddRange(toAdd);

        Assert.Equal(3, dict.Count);
        Assert.Equal(2, dict["b"]);
        Assert.Equal(3, dict["c"]);
    }

    [Fact]
    public void AddRange_Dictionary_DuplicateKey_ShouldSkip()
    {
        var dict = new Dictionary<string, int> { { "a", 1 } };
        var toAdd = new Dictionary<string, int> { { "a", 99 }, { "b", 2 } };

        dict.AddRange(toAdd);

        Assert.Equal(2, dict.Count);
        Assert.Equal(1, dict["a"]);
    }

    #endregion

    #region AddRange (ICollection)

    [Fact]
    public void AddRange_Collection_ShouldAddAllItems()
    {
        ICollection<int> list = new List<int> { 1 };
        list.AddRange(new[] { 2, 3, 4 });
        Assert.Equal(4, list.Count);
    }


    #endregion
}
