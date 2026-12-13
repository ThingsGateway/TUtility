namespace TUtility;

/// <summary>保持租约原有泛型约束，让等待源只持有一个池引用。两个操作都由已持锁的源调用。</summary>
internal interface IWaitOwner<T>
{
    /// <summary>当前池及所属等待源共用的锁。</summary>
    Lock Gate { get; }

    /// <summary>移除同一次租用的登记和超时。</summary>
    void Remove(AsyncWaitDataSource<T> source);

    /// <summary>清理和消费结束后归还缓存。</summary>
    void Return(AsyncWaitDataSource<T> source);
}
