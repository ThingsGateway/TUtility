namespace TUtility;

/// <summary>保存一组取消输入及其活动租用数，所有状态由所属缓存的锁保护。</summary>
internal sealed class LinkedCancellationTokenEntry
{
    /// <summary>本条目拥有的组合源，在缓存与全部租用者均退出后释放。</summary>
    internal required CancellationTokenSource Source;

    /// <summary>第一个输入的身份，用于判断能否复用已有链接。</summary>
    internal CancellationToken Token1;

    /// <summary>第二个输入的身份，用于判断能否复用已有链接。</summary>
    internal CancellationToken Token2;

    /// <summary>第三个输入的身份，保留原缓存入口的三输入合同。</summary>
    internal CancellationToken Token3;

    /// <summary>尚未归还的租约数，阻止输入更换或缓存释放提前解除取消关联。</summary>
    internal int Borrowers;
}
