

using System.Text.Json.Serialization;

using TouchSocket.Core;

namespace TUtility;

/// <summary>
/// 操作接口，继承<see cref="IRequestInfo"/>后可直接用于适配器
/// </summary>
public interface IOperResult : IRequestInfo
{
    /// <summary>
    /// 获取不限定类型的返回对象，供统一响应等非泛型边界读取。
    /// </summary>
    /// <returns>泛型操作结果的返回对象；非泛型操作结果返回 <see langword="null"/>。</returns>
    object? GetContent() => null;

    /// <summary>
    /// 返回消息
    /// </summary>
    string? ErrorMessage { get; set; }

    /// <summary>
    /// 异常堆栈
    /// </summary>
    [JsonIgnore]
    public Exception? Exception { get; set; }

    /// <summary>
    /// 是否成功
    /// </summary>
    bool IsSuccess { get; }

    /// <summary>
    /// 错误代码，不为0时判定为失败
    /// </summary>
    int? OperCode { get; set; }
}

/// <summary>
/// 操作接口
/// </summary>
public interface IOperResult<out T> : IOperResult
{
    /// <inheritdoc/>
    object? IOperResult.GetContent() => Content;

    /// <summary>
    /// 返回对象
    /// </summary>
    T? Content { get; }
}

/// <summary>
/// 操作接口
/// </summary>
public interface IOperResult<out T, out T2> : IOperResult<T>
{
    /// <summary>
    /// 返回对象
    /// </summary>
    T2? Content2 { get; }
}

/// <summary>
/// 操作接口
/// </summary>
public interface IOperResult<out T, out T2, out T3> : IOperResult<T, T2>
{
    /// <summary>
    /// 返回对象
    /// </summary>
    T3? Content3 { get; }
}
