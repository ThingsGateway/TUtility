


namespace TUtility;

/// <inheritdoc cref="IOperResult"/>
public class OperResultClass : IOperResult
{
    /// <summary>
    /// 异常堆栈
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Exception? Exception { get; set; }

    /// <summary>
    /// 从另一个操作对象中赋值信息
    /// </summary>
    public OperResultClass(IOperResult operResult)
    {
        OperCode = operResult.OperCode;
        ErrorMessage = operResult.ErrorMessage;
        Exception = operResult.Exception;
    }
    /// <summary>
    /// 从另一个操作对象中赋值信息
    /// </summary>
    public OperResultClass(OperResult operResult)
    {
        OperCode = operResult.OperCode;
        ErrorMessage = operResult.ErrorMessage;
        Exception = operResult.Exception;
    }
    /// <summary>
    /// 传入错误信息
    /// </summary>
    /// <param name="msg"></param>
    public OperResultClass(string msg)
    {
        OperCode = 500;
        ErrorMessage = msg;
    }

    /// <summary>
    /// 传入异常堆栈
    /// </summary>
    public OperResultClass(Exception? ex)
    {
        OperCode = 500;
        Exception = ex;
        ErrorMessage = ex?.Message;

    }

    /// <summary>
    /// 传入错误信息与异常堆栈
    /// </summary>
    public OperResultClass(string msg, Exception? ex) : this(ex)
    {
        ErrorMessage = msg;
    }

    /// <summary>
    /// 默认构造，操作结果会是成功
    /// </summary>
    public OperResultClass()
    {
    }

    /// <inheritdoc/>
    public int? OperCode { get; set; }

    /// <inheritdoc/>
    public bool IsSuccess => OperCode == null || OperCode == 0;

    /// <inheritdoc/>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// 返回一个成功结果，并带有结果值
    /// </summary>
    public static OperResult<T> CreateSuccessResult<T>(T content)
    {
        return new() { Content = content };
    }

    /// <summary>
    /// 返回错误信息与异常堆栈等信息
    /// </summary>
    /// <returns></returns>
    public override string ToString()
    {
        string messageString = ErrorMessage == null ? string.Empty : $"ErrorMessage:{ErrorMessage}";
        string exceptionString = Exception == null ? string.Empty : ErrorMessage == null ? $"Exception:{Exception}" : $"{Environment.NewLine}Exception:{Exception}";

        return $"{messageString}{exceptionString}";
    }
}
/// <inheritdoc/>
public class OperResultClass<T> : OperResultClass, IOperResult<T>
{
    /// <inheritdoc/>
    public OperResultClass() : base()
    {
    }

    /// <inheritdoc/>
    public OperResultClass(IOperResult operResult) : base(operResult)
    {
    }

    /// <inheritdoc/>
    public OperResultClass(OperResult operResult) : base(operResult)
    {
    }
    /// <inheritdoc/>
    public OperResultClass(string msg) : base(msg)
    {
    }

    /// <inheritdoc/>
    public OperResultClass(Exception? ex) : base(ex)
    {
    }

    /// <inheritdoc/>
    public OperResultClass(string msg, Exception? ex) : base(msg, ex)
    {
    }

    /// <inheritdoc/>
    public T? Content { get; set; }
}
