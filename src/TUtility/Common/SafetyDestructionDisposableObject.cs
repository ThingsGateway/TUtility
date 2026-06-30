using TouchSocket.Core;

namespace TUtility;

/// <summary>
/// 具有安全销毁功能的可释放对象
/// </summary>
public abstract class SafetyDestructionAsyncDisposableObject : SafetyAsyncDisposableObject
{
    /// <summary>
    /// 析构函数
    /// </summary>
    ~SafetyDestructionAsyncDisposableObject()
    {
        _ = this.DisposeAsync().AsTask();
    }
}

/// <summary>
/// 具有安全销毁功能的可释放对象。
/// </summary>
public abstract class SafetyDestructionDisposableObject : SafetyDisposableObject
{
    /// <summary>
    /// 析构函数
    /// </summary>
    ~SafetyDestructionDisposableObject()
    {
        this.SafeDispose();
    }
}
