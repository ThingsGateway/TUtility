namespace TUtility;

/// <summary>具有安全销毁功能的异步可释放对象。</summary>
public abstract class SafetyDestructionAsyncDisposableObject : SafetyAsyncDisposableObject
{
    /// <summary>在对象未显式释放时触发异步清理。</summary>
    ~SafetyDestructionAsyncDisposableObject()
    {
        _ = this.DisposeAsync().AsTask();
    }
}
