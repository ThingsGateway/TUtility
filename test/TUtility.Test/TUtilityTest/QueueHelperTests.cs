using System.Collections.Concurrent;

using Xunit;

namespace TUtility.Test.CommonTest;

public class QueueHelperTests
{
    #region Queue<T>.Take

    [Fact]
    public void Take_Queue_ShouldDequeueSpecifiedCount()
    {
        var queue = new Queue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);
        queue.Enqueue(4);
        queue.Enqueue(5);

        var result = queue.Take(3).ToList();

        Assert.Equal([1, 2, 3], result);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Take_Queue_MoreThanAvailable_ShouldReturnAll()
    {
        var queue = new Queue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);

        var result = queue.Take(10).ToList();

        Assert.Equal([1, 2], result);
        Assert.Empty(queue);
    }

    [Fact]
    public void Take_Queue_Zero_ShouldReturnEmpty()
    {
        var queue = new Queue<int>();
        queue.Enqueue(1);

        var result = queue.Take(0).ToList();

        Assert.Empty(result);
        Assert.Single(queue);
    }

    [Fact]
    public void Take_Queue_Null_ShouldReturnEmpty()
    {
        Queue<int> queue = null!;
        var result = queue.Take(5).ToList();
        Assert.Empty(result);
    }

    #endregion

    #region IProducerConsumerCollection<T>.Take

    [Fact]
    public void Take_ConcurrentBag_ShouldTakeSpecifiedCount()
    {
        var bag = new ConcurrentBag<int>(new[] { 1, 2, 3, 4, 5 });

        var result = ((IProducerConsumerCollection<int>)bag).Take(3).ToList();

        Assert.Equal(3, result.Count);
        Assert.Equal(2, bag.Count);
    }

    [Fact]
    public void Take_ConcurrentBag_Null_ShouldReturnEmpty()
    {
        IProducerConsumerCollection<int> collection = null!;
        var result = collection.Take(5).ToList();
        Assert.Empty(result);
    }

    #endregion

    #region ConcurrentQueue<T>.ToListWithDequeue

    [Fact]
    public void ToListWithDequeue_ShouldDequeueAll_WhenNoMaxCount()
    {
        var queue = new ConcurrentQueue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);

        var result = queue.ToListWithDequeue();

        Assert.Equal([1, 2, 3], result);
        Assert.Empty(queue);
    }

    [Fact]
    public void ToListWithDequeue_WithMaxCount_ShouldDequeueLimitedItems()
    {
        var queue = new ConcurrentQueue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);
        queue.Enqueue(4);
        queue.Enqueue(5);

        var result = queue.ToListWithDequeue(3);

        Assert.Equal(3, result.Count);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void ToListWithDequeue_MaxCountLargerThanQueue_ShouldDequeueAll()
    {
        var queue = new ConcurrentQueue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);

        var result = queue.ToListWithDequeue(100);

        Assert.Equal([1, 2], result);
        Assert.Empty(queue);
    }

    [Fact]
    public void ToListWithDequeue_EmptyQueue_ShouldReturnEmpty()
    {
        var queue = new ConcurrentQueue<int>();
        var result = queue.ToListWithDequeue();
        Assert.Empty(result);
    }

    #endregion

    #region Queue<T>.IsEmpty extension

    [Fact]
    public void IsEmpty_EmptyQueue_ShouldReturnTrue()
    {
        var queue = new Queue<int>();
        Assert.True(queue.IsEmpty);
    }

    [Fact]
    public void IsEmpty_NonEmptyQueue_ShouldReturnFalse()
    {
        var queue = new Queue<int>();
        queue.Enqueue(1);
        Assert.False(queue.IsEmpty);
    }

    #endregion
}
