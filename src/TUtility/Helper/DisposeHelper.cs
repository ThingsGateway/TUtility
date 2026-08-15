using System.Collections;
using System.ComponentModel;
using System.Runtime.Serialization;
using System.Xml.Serialization;

using TouchSocket.Core;

namespace TUtility;
/// <summary>具有是否已释放的接口</summary>
public interface IDisposableValue
{
    /// <summary>是否已经释放</summary>
    [XmlIgnore, IgnoreDataMember]
    Boolean DisposedValue { get; }
}
/// <summary>销毁助手。扩展方法专用</summary>
[EditorBrowsable(EditorBrowsableState.Advanced)]
public static class DisposeHelper
{

    #region IDisposable

    /// <summary>
    /// 安全地取消 <see cref="CancellationTokenSource"/>，并返回操作结果。
    /// </summary>
    /// <param name="tokenSource">要取消的 <see cref="CancellationTokenSource"/>。</param>
    /// <returns>一个 <see cref="Result"/> 对象，表示操作的结果。</returns>
    public static async Task<OperResult> SafeCancelAsync(this CancellationTokenSource tokenSource)
    {
        if (tokenSource is null)
        {
            return OperResult.Success;
        }
        try
        {
            await tokenSource.CancelAsync().ConfigureAwait(false);
            return OperResult.Success;
        }
        catch (ObjectDisposedException ex)
        {
            return new OperResult(ex);
        }
        catch (Exception ex)
        {
            return new OperResult(ex);
        }
    }
    /// <summary>
    /// 安全性释放（不用判断对象是否为空）。不会抛出任何异常。
    /// </summary>
    /// <param name="dis"></param>
    /// <returns>释放状态，当对象为<see langword="null"/>，或者已被释放时，均会返回<see cref="Result.Success"/>，只有实际在释放时遇到异常时，才显示其他状态。</returns>
    public static async Task<OperResult> SafeDisposeAsync(this IAsyncDisposable dis)
    {
        if (dis == default)
        {
            return OperResult.Success;
        }
        try
        {
            await dis.DisposeAsync().ConfigureAwait(false);
            return OperResult.Success;
        }
        catch (Exception ex)
        {
            return new OperResult(ex);
        }
    }

    #endregion IDisposable


    /// <summary>尝试销毁对象，如果有<see cref="IDisposable"/>则调用</summary>
    /// <param name="obj"></param>
    /// <returns></returns>
    public static Object? TryDispose(this Object? obj)
    {
        if (obj == null) return obj;

        // 列表元素销毁
        if (obj is IEnumerable ems)
        {
            // 对于枚举成员，先考虑添加到列表，再逐个销毁，避免销毁过程中集合改变
            if (obj is not IList list)
            {
                list = new List<Object>();
                foreach (var item in ems)
                {
                    if (item is IDisposable) list.Add(item);
                }
            }
            foreach (var item in list)
            {
                if (item is IDisposable disp)
                {
                    try
                    {
                        //(item as IDisposable).SafeDispose();
                        // 只需要释放一层，不需要递归
                        // 因为一般每一个对象负责自己内部成员的释放
                        disp.Dispose();
                    }
                    catch { }
                }
            }
        }
        // 对象销毁
        if (obj is IDisposable disp2)
        {
            try
            {
                disp2.Dispose();
            }
            catch { }
        }

        return obj;
    }
}